"""STS2_Things (尖塔：琐事) v3.0.0 — 征程 / The Journey
Steam Workshop Main Icon (1:1, Dual Variant) & 10-Slide Flagship Showcase Generator.

Outputs (strictly local staging — does NOT modify ModUploader workspace or upload):
  STS2_Things/build/workshop/v3.0.0/
    masters_hd/         Full lossless 1024x1024 icons & 1920x1080 showcase PNGs
    steam_png/          ModUploader / ISteamUGC ready 24-bit RGB PNGs (strictly < 940 KB)
    steam_jpg_1080p/    Native 1024x1024 & 1920x1080 high-quality progressive JPEGs (< 940 KB)
    review/             Multi-scale Steam grid icon audit, 10-slide contact sheet & v2->v3 compare
    manifest_v3.json    Dimensions, byte sizes & SHA-256 hashes for every output
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont

WORKSPACE = Path(__file__).resolve().parents[2]
MOD = WORKSPACE / "STS2_Things"
PROMO = WORKSPACE / "promo_v2"
ARCHIVE = WORKSPACE / "archive"
OLD_WORKSHOP = Path("D:/Download/ModUploader-win-x64/STS2_Things-workshop")

if str(PROMO / "tools") not in sys.path:
    sys.path.insert(0, str(PROMO / "tools"))

from sts2_chrome import (  # noqa: E402
    DepthsMapIntroRenderer,
    STS2ParticleBank,
    STS_BLUE,
    STS_CREAM,
    STS_GOLD,
    STS_GOLD_OUTLINE,
    STS_SLATE_OUTLINE,
    V111,
    composite_bgra,
    composite_combat_reticle,
    make_dialogue_panel,
    make_hover_tip_panel,
    pil_to_bgra,
    render_sts2_card,
)
from edit_v2 import make_sts2_music_icon  # noqa: E402

OUT_ROOT = MOD / "build/workshop/v3.0.0"
OUT_MASTERS = OUT_ROOT / "masters_hd"
OUT_STEAM_PNG = OUT_ROOT / "steam_png"
OUT_STEAM_PNG_PREV = OUT_STEAM_PNG / "previews"
OUT_STEAM_JPG = OUT_ROOT / "steam_jpg_1080p"
OUT_STEAM_JPG_PREV = OUT_STEAM_JPG / "previews"
OUT_REVIEW = OUT_ROOT / "review"

for _d in (OUT_MASTERS, OUT_STEAM_PNG, OUT_STEAM_PNG_PREV, OUT_STEAM_JPG, OUT_STEAM_JPG_PREV, OUT_REVIEW):
    _d.mkdir(parents=True, exist_ok=True)

W, H = 1920, 1080
MAX_STEAM_BYTES = 940 * 1024  # Safe cushion under Steam UGC hard 1,048,576 B (1 MiB) limit

# Live 60fps clips (v3.0.0)
CLIP_IB = MOD / "build/trailer_live/bosses_60fps/ib_8worlds_sweep_1080p60.mp4"
CLIP_SM1 = MOD / "build/trailer_live/bosses_60fps/sm_01_moon_rise_1080p60.mp4"
CLIP_SM2 = MOD / "build/trailer_live/bosses_60fps/sm_02_sun_rise_1080p60.mp4"
CLIP_SM3 = MOD / "build/trailer_live/bosses_60fps/sm_03_eclipse_fusion_1080p60.mp4"
CLIP_SET = MOD / "build/trailer_live/bosses_60fps/settings_showcase_1080p60.mp4"
CLIP_REST_STATION = MOD / "build/trailer_live/rest/live_station_1080p60.mp4"
CLIP_REST_CORRIDOR = MOD / "build/trailer_live/rest/live_corridor_dusk_1080p60.mp4"
MAP_JOURNEY = MOD / "build/trailer_live/map/live_journey_map_full.png"
MONSTERS_DIR = MOD / "build/trailer_live/monsters"
V6_MP4 = ARCHIVE / "media/promo_v6/STS2_Things_v1.25.0_promo_v6_1080p60.mp4"

PARTICLES = STS2ParticleBank()
RELIC_FRAME_RAW = Image.open(V111 / "images/packed/inspect_relic_screen/relic_inspect_frame.png").convert("RGBA")

# Palette tokens (STS2 gold-filigree dark obsidian DNA)
GOLD_LIGHT = (255, 245, 202)
GOLD_MID = (242, 200, 96)
GOLD_DEEP = (196, 138, 42)
GOLD_STROKE = (26, 16, 6)
BRASS_LINE = (224, 182, 88)
IVORY_TEXT = (244, 236, 218)
ICE_BLUE = (152, 214, 245)
SLATE_STROKE = (10, 13, 18)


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
    raise FileNotFoundError(f"Font not found: {candidates}")


FONT_ZH_BOLD = _find_font(["SourceHanSerifSC-Bold.otf", "NotoSerifCJKsc-Bold.otf", "SourceHanSerifCN-Bold.otf"])
FONT_ZH_MED = _find_font(["SourceHanSerifSC-Medium.otf", "SourceHanSerifSC-SemiBold.otf", "SourceHanSerifSC-Regular.otf"])
FONT_EN_BOLD = _find_font(["spectral_bold.ttf", "kreon_bold.ttf", "Spectral-Bold.ttf"])
FONT_EN_KREON = _find_font(["kreon_bold.ttf", "spectral_bold.ttf"])

_FONT_CACHE: dict[tuple[str, int], ImageFont.FreeTypeFont] = {}


def get_font(path: str, size: int) -> ImageFont.FreeTypeFont:
    key = (path, max(8, int(size)))
    if key not in _FONT_CACHE:
        _FONT_CACHE[key] = ImageFont.truetype(path, key[1])
    return _FONT_CACHE[key]


# ---------------------------------------------------------------------------
# Frame loading & geometry helpers
# ---------------------------------------------------------------------------
def grab_frame_idx(path: Path, frame_idx: int) -> Image.Image:
    cap = cv2.VideoCapture(str(path))
    if not cap.isOpened():
        raise FileNotFoundError(path)
    n = max(1, int(cap.get(cv2.CAP_PROP_FRAME_COUNT)))
    fi = max(0, min(n - 1, int(frame_idx)))
    cap.set(cv2.CAP_PROP_POS_FRAMES, fi)
    ok, bgr = cap.read()
    cap.release()
    if not ok or bgr is None:
        raise RuntimeError(f"Failed reading {path} frame {fi}")
    return Image.fromarray(cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)).convert("RGBA")


def grab_frame_sec(path: Path, sec: float) -> Image.Image:
    cap = cv2.VideoCapture(str(path))
    if not cap.isOpened():
        raise FileNotFoundError(path)
    fps = float(cap.get(cv2.CAP_PROP_FPS) or 60.0)
    n = max(1, int(cap.get(cv2.CAP_PROP_FRAME_COUNT)))
    fi = max(0, min(n - 1, int(round(sec * fps))))
    cap.set(cv2.CAP_PROP_POS_FRAMES, fi)
    ok, bgr = cap.read()
    cap.release()
    if not ok or bgr is None:
        raise RuntimeError(f"Failed reading {path} @ {sec:.2f}s (frame {fi})")
    return Image.fromarray(cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)).convert("RGBA")


def load_rgba(path: Path) -> Image.Image:
    return Image.open(path).convert("RGBA")


def cover_crop(im: Image.Image, tw: int, th: int, cx_frac: float = 0.5, cy_frac: float = 0.5, zoom: float = 1.0) -> Image.Image:
    sw, sh = im.size
    tar = tw / th
    sar = sw / sh
    if sar >= tar:
        ch = sh / zoom
        cw = ch * tar
    else:
        cw = sw / zoom
        ch = cw / tar
    cw = min(cw, sw)
    ch = min(ch, sh)
    x0 = max(0.0, min(sw - cw, sw * cx_frac - cw * 0.5))
    y0 = max(0.0, min(sh - ch, sh * cy_frac - ch * 0.5))
    crop = im.crop((int(round(x0)), int(round(y0)), int(round(x0 + cw)), int(round(y0 + ch))))
    return crop.resize((tw, th), Image.Resampling.LANCZOS)


def contain_crop(im: Image.Image, tw: int, th: int, bg_rgba=(12, 16, 22, 255)) -> Image.Image:
    out = Image.new("RGBA", (tw, th), bg_rgba)
    cp = im.copy()
    cp.thumbnail((tw, th), Image.Resampling.LANCZOS)
    out.alpha_composite(cp, ((tw - cp.width) // 2, (th - cp.height) // 2))
    return out


def make_soft_glow(w: int, h: int, rgb: tuple[int, int, int], alpha: int = 85, power: float = 2.0) -> Image.Image:
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    nx = (xx - (w - 1) * 0.5) / max(1.0, w * 0.5)
    ny = (yy - (h - 1) * 0.5) / max(1.0, h * 0.5)
    r = np.sqrt(nx * nx + ny * ny)
    a = np.clip(1.0 - r, 0.0, 1.0) ** power
    arr = np.zeros((h, w, 4), dtype=np.uint8)
    arr[:, :, 0] = rgb[0]
    arr[:, :, 1] = rgb[1]
    arr[:, :, 2] = rgb[2]
    arr[:, :, 3] = np.clip(a * alpha, 0, 255).astype(np.uint8)
    return Image.fromarray(arr, mode="RGBA")


def build_dark_backdrop(src: Image.Image | Path, tint_rgb: tuple[int, int, int], brighten: float = 0.24, blur: float = 10.0) -> Image.Image:
    im = load_rgba(src) if isinstance(src, Path) else src.copy()
    im = cover_crop(im, W, H, 0.5, 0.5, 1.05).convert("RGB")
    if blur > 0:
        im = im.filter(ImageFilter.GaussianBlur(radius=blur))
    arr = np.asarray(im, dtype=np.float32) * brighten
    tint = np.array(tint_rgb, dtype=np.float32)[None, None, :]
    arr = arr * 0.68 + tint * 0.65
    # Deep radial vignette so foreground cards & gold typography pop effortlessly
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    nx = (xx - W * 0.5) / (W * 0.58)
    ny = (yy - H * 0.46) / (H * 0.62)
    vig = np.clip(1.0 - 0.56 * ((nx * nx + ny * ny) ** 1.25), 0.24, 1.0)[:, :, None]
    arr = np.clip(arr * vig, 0, 255).astype(np.uint8)
    return Image.fromarray(arr, mode="RGB").convert("RGBA")


def add_ambient_particles(canvas: Image.Image, seed: int, rgb: tuple[int, int, int] = GOLD_MID, count: int = 38) -> Image.Image:
    rng = np.random.default_rng(seed)
    out = canvas.copy()
    for _ in range(count):
        px = int(rng.integers(24, canvas.width - 24))
        py = int(rng.integers(16, canvas.height - 16))
        rad = int(rng.integers(3, 14))
        al = int(rng.integers(26, 98))
        g = make_soft_glow(rad * 4, rad * 4, rgb, alpha=al, power=2.4)
        out.alpha_composite(g, (px - rad * 2, py - rad * 2))
        if rad <= 6 and rng.random() < 0.45:
            d = ImageDraw.Draw(out)
            d.ellipse((px - 1, py - 1, px + 1, py + 1), fill=(255, 248, 224, min(220, al + 90)))
    return out


# ---------------------------------------------------------------------------
# 2x Supersampled Metallic Gold Foil & Crisp Anti-Broken-Stroke Typography
# ---------------------------------------------------------------------------
def _apply_vertical_gradient(mask_l: Image.Image, c_top: tuple[int, int, int], c_mid: tuple[int, int, int], c_bot: tuple[int, int, int], mid_pos: float = 0.44) -> Image.Image:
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
        rgb[lo, :, :] = (ct * (1.0 - u) + cm * u)[:, None, :]
    if np.any(hi):
        u = ((t[hi] - mid_pos) / max(1e-4, 1.0 - mid_pos))[:, None]
        rgb[hi, :, :] = (cm * (1.0 - u) + cb * u)[:, None, :]
    out = np.zeros((h, w, 4), dtype=np.uint8)
    out[:, :, :3] = np.clip(rgb, 0, 255).astype(np.uint8)
    out[:, :, 3] = ma
    return Image.fromarray(out, mode="RGBA")


def render_gold_text(
    text: str,
    size: int,
    *,
    font_path: str = FONT_ZH_BOLD,
    tracking: float = 1.6,
    stroke: float = 2.6,
    shadow_offset: tuple[int, int] = (0, 3),
    shadow_blur: float = 4.0,
    shadow_alpha: int = 195,
    max_width: int | None = None,
    c_top: tuple[int, int, int] = GOLD_LIGHT,
    c_mid: tuple[int, int, int] = GOLD_MID,
    c_bot: tuple[int, int, int] = GOLD_DEEP,
    stroke_rgb: tuple[int, int, int] = GOLD_STROKE,
) -> Image.Image:
    """2x supersampled metallic gold-foil serif text with crisp outer stroke (never eats thin glyphs)."""
    ss = 2
    s_px = size * ss
    tr = tracking * ss
    f = get_font(font_path, s_px)
    widths = [f.getlength(ch) for ch in text]
    total_w = int(math.ceil(sum(widths) + max(0, len(text) - 1) * tr))
    if max_width is not None and total_w > max_width * ss:
        scale_down = (max_width * ss) / max(1.0, float(total_w))
        s_px = max(16, int(round(s_px * scale_down)))
        tr *= scale_down
        f = get_font(font_path, s_px)
        widths = [f.getlength(ch) for ch in text]
        total_w = int(math.ceil(sum(widths) + max(0, len(text) - 1) * tr))

    ascent, descent = f.getmetrics()
    pad = int(math.ceil((stroke + shadow_blur + 10) * ss))
    cw = total_w + pad * 2
    ch_h = ascent + descent + pad * 2

    # 1. Pure unstroked fill mask
    fill_mask = Image.new("L", (cw, ch_h), 0)
    df = ImageDraw.Draw(fill_mask)
    x = float(pad)
    for ch, gw in zip(text, widths):
        df.text((x, pad), ch, font=f, fill=255)
        x += gw + tr

    # 2. Outer stroke mask drawn cleanly BEHIND fill
    st_px = max(0, int(round(stroke * ss)))
    stroke_mask = Image.new("L", (cw, ch_h), 0)
    if st_px > 0:
        ds = ImageDraw.Draw(stroke_mask)
        x = float(pad)
        for ch, gw in zip(text, widths):
            ds.text((x, pad), ch, font=f, fill=255, stroke_width=st_px, stroke_fill=255)
            x += gw + tr

    # 3. Soft drop shadow behind stroke
    base = Image.new("RGBA", (cw, ch_h), (0, 0, 0, 0))
    if shadow_alpha > 0:
        sh_src = stroke_mask if st_px > 0 else fill_mask
        sh_blur = sh_src.filter(ImageFilter.GaussianBlur(radius=shadow_blur * ss))
        sh_a = (np.asarray(sh_blur, dtype=np.float32) * (shadow_alpha / 255.0)).astype(np.uint8)
        sh_rgba = np.zeros((ch_h, cw, 4), dtype=np.uint8)
        sh_rgba[:, :, :3] = (6, 4, 2)
        sh_rgba[:, :, 3] = sh_a
        base.alpha_composite(Image.fromarray(sh_rgba, mode="RGBA"), (shadow_offset[0] * ss, shadow_offset[1] * ss))

    if st_px > 0:
        st_arr = np.zeros((ch_h, cw, 4), dtype=np.uint8)
        st_arr[:, :, :3] = stroke_rgb
        st_arr[:, :, 3] = np.asarray(stroke_mask, dtype=np.uint8)
        base.alpha_composite(Image.fromarray(st_arr, mode="RGBA"))

    grad_fill = _apply_vertical_gradient(fill_mask, c_top, c_mid, c_bot)
    base.alpha_composite(grad_fill)

    bbox = base.getbbox()
    if bbox:
        base = base.crop(bbox)
    tw = max(1, int(round(base.width / ss)))
    th = max(1, int(round(base.height / ss)))
    return base.resize((tw, th), Image.Resampling.LANCZOS)


def render_crisp_text(
    text: str,
    size: int,
    *,
    font_path: str = FONT_ZH_MED,
    fill: tuple[int, int, int] = IVORY_TEXT,
    stroke_rgb: tuple[int, int, int] = SLATE_STROKE,
    stroke: float = 1.8,
    tracking: float = 1.0,
    shadow_alpha: int = 180,
    max_width: int | None = None,
) -> Image.Image:
    """2x supersampled clean solid text (supports `◆` rendered as vector antique-gold diamond)."""
    if "◆" in text:
        parts = [p.strip() for p in text.split("◆") if p.strip()]
        return render_diamond_joined(
            parts, size, font_path=font_path, fill=fill, stroke_rgb=stroke_rgb,
            stroke=stroke, tracking=tracking, shadow_alpha=shadow_alpha, max_width=max_width,
        )
    return render_gold_text(
        text, size, font_path=font_path, tracking=tracking, stroke=stroke,
        shadow_offset=(0, 2), shadow_blur=2.6, shadow_alpha=shadow_alpha,
        max_width=max_width, c_top=fill, c_mid=fill, c_bot=fill, stroke_rgb=stroke_rgb,
    )


def render_diamond_joined(
    parts: list[str],
    size: int,
    *,
    font_path: str = FONT_EN_BOLD,
    fill: tuple[int, int, int] = IVORY_TEXT,
    diamond_rgb: tuple[int, int, int] = GOLD_MID,
    stroke_rgb: tuple[int, int, int] = SLATE_STROKE,
    stroke: float = 1.6,
    tracking: float = 1.6,
    shadow_alpha: int = 185,
    gap: int | None = None,
    max_width: int | None = None,
) -> Image.Image:
    """Join text tokens with crisp vector-drawn antique-gold 4-point diamonds (eliminates font middot bugs)."""
    eff_size = size
    for _ in range(5):
        sprs = [
            render_gold_text(
                p, eff_size, font_path=font_path, tracking=tracking, stroke=stroke,
                shadow_offset=(0, 2), shadow_blur=2.4, shadow_alpha=shadow_alpha,
                c_top=fill, c_mid=fill, c_bot=fill, stroke_rgb=stroke_rgb,
            )
            for p in parts
        ]
        d_r = max(3, int(round(eff_size * 0.19)))
        g = gap if gap is not None else max(9, int(round(eff_size * 0.58)))
        tot_w = sum(s.width for s in sprs) + max(0, len(sprs) - 1) * (g * 2 + d_r * 2)
        if max_width is None or tot_w <= max_width or eff_size <= 13:
            break
        eff_size = max(13, int(eff_size * (max_width / tot_w) * 0.96))

    tot_h = max((s.height for s in sprs), default=eff_size) + 4
    out = Image.new("RGBA", (max(1, tot_w + 4), tot_h), (0, 0, 0, 0))
    d = ImageDraw.Draw(out)
    cx = 2
    mid_y = tot_h // 2 - 1
    for i, s in enumerate(sprs):
        out.alpha_composite(s, (cx, (tot_h - s.height) // 2))
        cx += s.width
        if i < len(sprs) - 1:
            dx = cx + g + d_r
            pts_o = [(dx, mid_y - d_r - 1), (dx + d_r + 1, mid_y), (dx, mid_y + d_r + 1), (dx - d_r - 1, mid_y)]
            pts_i = [(dx, mid_y - d_r), (dx + d_r, mid_y), (dx, mid_y + d_r), (dx - d_r, mid_y)]
            d.polygon(pts_o, fill=(*GOLD_STROKE, 235))
            d.polygon(pts_i, fill=(*diamond_rgb, 255))
            cx += g * 2 + d_r * 2
    return out


# ---------------------------------------------------------------------------
# Authentic STS2 Chrome: Tapered Brass Header, Double-Bevel Frames, Pills
# ---------------------------------------------------------------------------
def draw_brass_divider(canvas: Image.Image, cx: int, y: int, half_w: int, diamond_r: int = 6) -> None:
    line = Image.new("RGBA", (half_w * 2 + 24, diamond_r * 4 + 8), (0, 0, 0, 0))
    lw, lh = line.size
    my = lh // 2
    arr = np.zeros((lh, lw, 4), dtype=np.uint8)
    xs = np.arange(lw, dtype=np.float32)
    dist = np.abs(xs - lw * 0.5) / max(1.0, float(half_w))
    alpha = np.clip(1.0 - dist ** 1.55, 0.0, 1.0)
    arr[my - 1:my + 2, :, 0] = BRASS_LINE[0]
    arr[my - 1:my + 2, :, 1] = BRASS_LINE[1]
    arr[my - 1:my + 2, :, 2] = BRASS_LINE[2]
    arr[my, :, 3] = (alpha * 245).astype(np.uint8)
    arr[my - 1, :, 3] = (alpha * 95).astype(np.uint8)
    arr[my + 1, :, 3] = (alpha * 95).astype(np.uint8)
    line = Image.fromarray(arr, mode="RGBA")
    d = ImageDraw.Draw(line)
    mx = lw // 2
    r = diamond_r
    d.polygon([(mx, my - r - 2), (mx + r + 2, my), (mx, my + r + 2), (mx - r - 2, my)], fill=(*GOLD_STROKE, 240))
    d.polygon([(mx, my - r), (mx + r, my), (mx, my + r), (mx - r, my)], fill=(*GOLD_LIGHT, 255))
    d.polygon([(mx, my - r + 2), (mx + r - 2, my), (mx, my + r - 2), (mx - r + 2, my)], fill=(*GOLD_MID, 255))
    canvas.alpha_composite(line, (cx - lw // 2, y - lh // 2))


def draw_poster_header(canvas: Image.Image, title_zh: str, sub_en: str, *, version_pill: str | None = None) -> None:
    t_spr = render_gold_text(title_zh, 56, tracking=4.5, stroke=3.4, shadow_offset=(0, 4), shadow_blur=5.0, max_width=1580)
    s_spr = render_crisp_text(
        sub_en, 20, font_path=FONT_EN_BOLD, fill=IVORY_TEXT, stroke=1.8, tracking=2.1, max_width=1680,
    )
    tx = W // 2 - t_spr.width // 2
    ty = 26
    # Subtle radial warm bloom behind main title
    glow = make_soft_glow(min(1400, t_spr.width + 260), 130, GOLD_MID, alpha=42, power=2.2)
    canvas.alpha_composite(glow, (W // 2 - glow.width // 2, ty - 24))
    canvas.alpha_composite(t_spr, (tx, ty))

    if version_pill:
        pill = make_tag_pill(version_pill, bg=(122, 34, 34, 238), border=GOLD_LIGHT, text_size=17, pad_x=14, h=30)
        canvas.alpha_composite(pill, (tx + t_spr.width + 18, ty + (t_spr.height - pill.height) // 2 + 2))

    div_y = ty + t_spr.height + 12
    draw_brass_divider(canvas, W // 2, div_y, min(620, max(340, t_spr.width // 2 + 120)), diamond_r=6)
    canvas.alpha_composite(s_spr, (W // 2 - s_spr.width // 2, div_y + 11))


def make_tag_pill(
    text: str,
    *,
    bg: tuple[int, int, int, int] = (112, 32, 34, 238),
    border: tuple[int, int, int] = GOLD_MID,
    text_rgb: tuple[int, int, int] = GOLD_LIGHT,
    text_size: int = 18,
    pad_x: int = 14,
    h: int = 34,
    font_path: str | None = None,
) -> Image.Image:
    is_ascii = all(ord(c) < 128 or c in "◆·—-" for c in text)
    fp = font_path or (FONT_EN_BOLD if is_ascii else FONT_ZH_BOLD)
    spr = render_crisp_text(text, text_size, font_path=fp, fill=text_rgb, stroke=1.4, tracking=1.4)
    pw = spr.width + pad_x * 2
    pill = Image.new("RGBA", (pw, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(pill)
    d.rounded_rectangle((0, 0, pw - 1, h - 1), radius=5, fill=bg, outline=(12, 10, 8, 255), width=2)
    d.rounded_rectangle((2, 2, pw - 3, h - 3), radius=4, outline=(*border, 235), width=1)
    pill.alpha_composite(spr, ((pw - spr.width) // 2, (h - spr.height) // 2 - 1))
    return pill


def draw_filigree_corners(canvas: Image.Image, x: int, y: int, w: int, h: int, corner_px: int = 28, alpha: float = 0.90) -> None:
    """Paste unstretched authentic relic_inspect_frame brass corner flourishes onto any rectangle."""
    src = RELIC_FRAME_RAW
    sw, sh = src.size
    c_src = min(sw, sh) // 3
    patches = [
        (src.crop((0, 0, c_src, c_src)), (x - 4, y - 4)),
        (src.crop((sw - c_src, 0, sw, c_src)), (x + w - corner_px + 4, y - 4)),
        (src.crop((0, sh - c_src, c_src, sh)), (x - 4, y + h - corner_px + 4)),
        (src.crop((sw - c_src, sh - c_src, sw, sh)), (x + w - corner_px + 4, y + h - corner_px + 4)),
    ]
    for patch, pos in patches:
        p = patch.resize((corner_px, corner_px), Image.Resampling.LANCZOS)
        if alpha < 0.999:
            a = np.asarray(p, dtype=np.float32)
            a[:, :, 3] *= alpha
            p = Image.fromarray(a.astype(np.uint8), mode="RGBA")
        canvas.alpha_composite(p, pos)


def draw_framed_panel(
    canvas: Image.Image,
    art: Image.Image,
    x: int,
    y: int,
    w: int,
    h: int,
    *,
    title_zh: str | None = None,
    subtitle: str | None = None,
    subtitle_font: str = FONT_EN_BOLD,
    border_rgb: tuple[int, int, int] = (212, 174, 86),
    top_left_badge: Image.Image | None = None,
    top_right_badge: Image.Image | None = None,
    title_size: int = 28,
    sub_size: int = 17,
    with_reticle: bool = False,
    with_filigree: bool = False,
    grad_strength: int = 232,
    center_caption: bool = False,
) -> None:
    pad = 22
    sh = Image.new("RGBA", (w + pad * 2, h + pad * 2), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.rounded_rectangle((pad, pad + 6, pad + w, pad + h + 6), radius=6, fill=(0, 0, 0, 185))
    sh = sh.filter(ImageFilter.GaussianBlur(radius=11))
    canvas.alpha_composite(sh, (x - pad, y - pad))

    tile = art.resize((w, h), Image.Resampling.LANCZOS) if art.size != (w, h) else art.copy()

    if title_zh:
        t_spr = render_gold_text(title_zh, title_size, tracking=1.6, stroke=max(2.0, title_size * 0.085), max_width=w - 34)
        s_spr = (
            render_crisp_text(
                subtitle, sub_size, font_path=subtitle_font, fill=IVORY_TEXT,
                stroke=1.5, tracking=1.3 if subtitle_font == FONT_EN_BOLD else 0.8,
                max_width=w - 36,
            )
            if subtitle
            else None
        )
        if s_spr is not None:
            sub_y = h - 14 - s_spr.height
            title_y = sub_y - t_spr.height - 4
            grad_h = min(h, (h - title_y) + 64)
        else:
            title_y = h - 13 - t_spr.height
            grad_h = min(h, t_spr.height + 50)

        u = np.linspace(0.0, 1.0, max(1, grad_h), dtype=np.float32)
        ga = np.repeat((grad_strength * (u ** 1.38)).astype(np.uint8)[:, None], w, axis=1)
        g_arr = np.zeros((grad_h, w, 4), dtype=np.uint8)
        g_arr[:, :, :3] = (6, 8, 12)
        g_arr[:, :, 3] = ga
        tile.alpha_composite(Image.fromarray(g_arr, mode="RGBA"), (0, h - grad_h))

        if center_caption:
            tile.alpha_composite(t_spr, ((w - t_spr.width) // 2, title_y))
            if s_spr is not None:
                tile.alpha_composite(s_spr, ((w - s_spr.width) // 2, sub_y))
        else:
            tile.alpha_composite(t_spr, (18, title_y))
            if s_spr is not None:
                tile.alpha_composite(s_spr, (19, sub_y))

    if top_left_badge is not None:
        tile.alpha_composite(top_left_badge, (12, 12))
    if top_right_badge is not None:
        tile.alpha_composite(top_right_badge, (w - top_right_badge.width - 12, 12))

    # Crisp dark-obsidian outer bevel + antique-gold hairline + inner shadow line
    d = ImageDraw.Draw(tile)
    d.rectangle((0, 0, w - 1, h - 1), outline=(12, 15, 20, 255), width=4)
    d.rectangle((3, 3, w - 4, h - 4), outline=(*border_rgb, 240), width=2)
    d.rectangle((5, 5, w - 6, h - 6), outline=(14, 18, 24, 175), width=1)
    canvas.alpha_composite(tile, (x, y))

    if with_reticle:
        bgr = cv2.cvtColor(np.asarray(canvas.convert("RGB")), cv2.COLOR_RGB2BGR)
        composite_combat_reticle(bgr, x + w * 0.5, y + h * 0.5, w - 14.0, h - 14.0, alpha=0.88, corner_size=26)
        canvas.paste(Image.fromarray(cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)).convert("RGBA"), (0, 0))
    if with_filigree:
        draw_filigree_corners(canvas, x, y, w, h, corner_px=32, alpha=0.92)


def draw_bottom_ribbon(canvas: Image.Image, text_zh: str, y_center: int = 1024, icon: Image.Image | None = None) -> None:
    t_spr = render_crisp_text(text_zh, 23, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.8, tracking=1.2, max_width=1580)
    extra_w = (icon.width + 16) if icon is not None else 0
    pw = min(1790, t_spr.width + extra_w + 96)
    ph = 58
    panel = make_hover_tip_panel(pw, ph, alpha=0.95)
    # Subtle antique-gold top/bottom inner hairline
    pd = ImageDraw.Draw(panel)
    pd.rounded_rectangle((3, 3, pw - 4, ph - 4), radius=6, outline=(*BRASS_LINE, 115), width=1)
    xs = (pw - (t_spr.width + extra_w)) // 2
    if icon is not None:
        panel.alpha_composite(icon, (xs, (ph - icon.height) // 2))
        xs += icon.width + 14
    panel.alpha_composite(t_spr, (xs, (ph - t_spr.height) // 2 - 1))
    canvas.alpha_composite(panel, (W // 2 - pw // 2, y_center - ph // 2))


def make_boss_icon_badge(slug: str, size: int = 56, *, highlight: bool = False) -> Image.Image | None:
    """Crisp circular dark-slate brass seal using official high-res white map ink icons tinted antique gold."""
    candidates = [
        MOD / f"images/map/{slug}_boss_icon.png",
        MOD / f"images/ui/run_history/things_{slug}_boss_encounter.png",
        MOD / f"images/ui/run_history/{slug}_boss.png",
    ]
    src_p = next((p for p in candidates if p.is_file()), None)
    if src_p is None:
        return None
    raw = Image.open(src_p).convert("RGBA")
    arr = np.asarray(raw, dtype=np.float32)
    alpha = arr[:, :, 3]
    nz = alpha > 24
    if not np.any(nz):
        return None
    # Uniform gleaming antique-gold silhouette when monochrome white/grey mask (ensures Gravetide Slug & all 10 match!)
    rgb_std = float(np.std(arr[nz, :3], axis=1).mean())
    if rgb_std < 18.0:
        lum = arr[:, :, :3].mean(axis=2) / 255.0
        # Preserve internal line detail if grey-shaded; boost to bright gold
        boost = np.clip(lum * 1.15 + 0.12, 0.35, 1.0)
        tint = np.array(GOLD_LIGHT if highlight else GOLD_MID, dtype=np.float32)
        arr[:, :, 0] = np.clip(tint[0] * boost, 0, 255)
        arr[:, :, 1] = np.clip(tint[1] * boost, 0, 255)
        arr[:, :, 2] = np.clip(tint[2] * boost, 0, 255)
        raw = Image.fromarray(arr.astype(np.uint8), mode="RGBA")
    # Crop tight around non-transparent artwork
    bb = raw.getbbox()
    if bb:
        raw = raw.crop(bb)

    badge = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(badge)
    bg_col = (26, 22, 14, 232) if highlight else (15, 24, 32, 228)
    ring_col = GOLD_LIGHT if highlight else BRASS_LINE
    d.ellipse((0, 0, size - 1, size - 1), fill=(8, 10, 14, 255))
    d.ellipse((2, 2, size - 3, size - 3), fill=bg_col, outline=(*ring_col, 245), width=2)
    inner = int(size * 0.68)
    raw.thumbnail((inner, inner), Image.Resampling.LANCZOS)
    badge.alpha_composite(raw, ((size - raw.width) // 2, (size - raw.height) // 2))
    return badge


# ---------------------------------------------------------------------------
# Logo Variant Builder (Classic Cyan II vs Trailer Pure-Gold II)
# ---------------------------------------------------------------------------
def load_logo(gold_ii: bool = False) -> Image.Image:
    logo = load_rgba(ARCHIVE / "media/LOGO.png")
    if not gold_ii:
        return logo
    arr = np.asarray(logo, dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b, a = arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3]
    # Select cyan/teal pixels belonging to the Roman numeral "II" (and keep dark outline & gold letters intact!)
    is_cyan = (a > 20) & (b > r + 28) & (g > r + 18)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # Only recolor the "II" on the right side (x > 0.62*w, y < 0.65*h) AND tiny center flame subtly to diamond-ivory gold
    in_ii = is_cyan & (xx > w * 0.62) & (yy < h * 0.64)
    in_flame = is_cyan & (xx >= w * 0.40) & (xx <= w * 0.52) & (yy >= h * 0.12) & (yy <= h * 0.30)

    if np.any(in_ii):
        ys = np.where(in_ii)[0]
        y0, y1 = float(ys.min()), float(ys.max())
        t = np.clip((yy - y0) / max(1.0, y1 - y0), 0.0, 1.0)
        # Preserve diagonal brushed highlight grain from original cyan II!
        lum = (0.18 * r + 0.52 * g + 0.30 * b) / 255.0
        grain = np.clip((lum - 0.56) * 1.45 + 1.0, 0.62, 1.24)
        # Smooth metallic gold ramp sampled from Slay the SPIRE / Things palette
        gr = (255.0 * (1.0 - t) + 236.0 * t) * grain
        gg = (232.0 * (1.0 - t) + 158.0 * t) * grain
        gb = (122.0 * (1.0 - t) + 24.0 * t) * grain
        # Smooth blend weight by cyan chroma so anti-aliased black edge pixels stay clean dark gold!
        chroma = np.clip((np.maximum(g, b) - r) / 90.0, 0.0, 1.0)
        w_m = np.where(in_ii, chroma, 0.0)
        arr[:, :, 0] = np.clip(r * (1.0 - w_m) + gr * w_m, 0, 255)
        arr[:, :, 1] = np.clip(g * (1.0 - w_m) + gg * w_m, 0, 255)
        arr[:, :, 2] = np.clip(b * (1.0 - w_m) + gb * w_m, 0, 255)

    if np.any(in_flame):
        chroma = np.clip((np.maximum(g, b) - r) / 80.0, 0.0, 1.0)
        w_f = np.where(in_flame, chroma * 0.92, 0.0)
        arr[:, :, 0] = np.clip(r * (1.0 - w_f) + 255.0 * w_f, 0, 255)
        arr[:, :, 1] = np.clip(g * (1.0 - w_f) + 238.0 * w_f, 0, 255)
        arr[:, :, 2] = np.clip(b * (1.0 - w_f) + 165.0 * w_f, 0, 255)

    return Image.fromarray(arr.astype(np.uint8), mode="RGBA")


# ---------------------------------------------------------------------------
# 0. Main Steam Workshop Icons (1:1 1024x1024, Dual Variant: Cyan II & Gold II)
# ---------------------------------------------------------------------------
def build_cover(gold_ii: bool = False) -> Image.Image:
    S = 1024
    # Left world: 35mm Stormy Atlantic Humpback Whale · 现实之兽 (single continuous seamless surface!)
    ib_raw = grab_frame_idx(CLIP_IB, 895)
    ib_raw = ImageEnhance.Contrast(ib_raw).enhance(1.16)
    ib_raw = ImageEnhance.Sharpness(ib_raw).enhance(1.18)
    ib_raw = ImageEnhance.Color(ib_raw).enhance(1.12)
    # Cool moody stormy-Atlantic slate-blue grade + seamless reflected cloud sky above y=0
    ib_np = np.asarray(ib_raw.convert("RGB"), dtype=np.float32)
    ib_np[:, :, 0] *= 0.90
    ib_np[:, :, 1] *= 0.98
    ib_np[:, :, 2] *= 1.12
    ib_np_u8 = np.clip(ib_np, 0, 255).astype(np.uint8)
    pad_top_src = 560
    top_refl = np.vstack([ib_np_u8[:280], ib_np_u8[280:0:-1]]).copy()
    top_refl = cv2.GaussianBlur(top_refl, (0, 0), sigmaX=14.0, sigmaY=16.0)
    ft = np.linspace(0.18, 1.0, pad_top_src, dtype=np.float32)[:, None, None]
    storm_zenith = np.array([12.0, 20.0, 30.0], dtype=np.float32)[None, None, :]
    top_refl = np.clip(top_refl.astype(np.float32) * ft + storm_zenith * (1.0 - ft), 0, 255).astype(np.uint8)
    ib_ext = np.vstack([top_refl, ib_np_u8])
    # Invisible smooth blur strictly across the reflection line
    seam_band = cv2.GaussianBlur(ib_ext[pad_top_src - 36:pad_top_src + 36], (0, 0), sigmaX=4.0, sigmaY=12.0)
    blend_y = np.exp(-((np.arange(72, dtype=np.float32) - 36.0) / 16.0) ** 2)[:, None, None]
    ib_ext[pad_top_src - 36:pad_top_src + 36] = np.clip(
        ib_ext[pad_top_src - 36:pad_top_src + 36].astype(np.float32) * (1.0 - blend_y) + seam_band.astype(np.float32) * blend_y,
        0, 255,
    ).astype(np.uint8)
    # Bottom gentle extension so paste_y + height >= S cleanly
    pad_bot_src = 260
    bot_refl = cv2.GaussianBlur(ib_np_u8[-1:-1 - pad_bot_src:-1, :, :], (0, 0), sigmaX=10.0, sigmaY=12.0)
    ib_ext = np.vstack([ib_ext, (bot_refl.astype(np.float32) * 0.72).astype(np.uint8)])

    ib_ext_pil = Image.fromarray(ib_ext, mode="RGB")
    # Whale in f=895 spans roughly x=1040..1765 (center ~1400, 465)
    # At sc_l=0.61, full whale width ~440px -> barnacled snout tip, eye, flipper AND sweeping tail fluke ALL breathe cleanly inside x=28..468!
    sc_l = 0.61
    left_src = ib_ext_pil.resize((int(round(ib_ext_pil.width * sc_l)), int(round(ib_ext_pil.height * sc_l))), Image.Resampling.LANCZOS)
    # Paste directly (only x <= 574 is visible left of the diagonal seam — never clamp against S=1024!)
    left_layer = Image.new("RGBA", (S, S), (14, 22, 32, 255))
    paste_x = 250 - int(round(1385 * sc_l))
    paste_y = 678 - int(round((462 + pad_top_src) * sc_l))
    left_layer.paste(left_src.convert("RGBA"), (paste_x, paste_y))

    # Right world: Total Solar Eclipse Diamond Ring · 未竟之作 #A???? 明 (SINGLE eclipse — clean twilight sky above!)
    sm_raw = grab_frame_idx(CLIP_SM3, 720)
    sm_raw = ImageEnhance.Color(sm_raw).enhance(1.16)
    sm_raw = ImageEnhance.Contrast(sm_raw).enhance(1.07)
    sm_np = np.asarray(sm_raw.convert("RGB"), dtype=np.float32)
    # Pure velvety indigo-violet-rose twilight sky sampled strictly from outer sky (zero black moon!)
    yy_s, xx_s = np.mgrid[0:S, 0:S].astype(np.float32)
    sky_t = np.clip(yy_s / 520.0, 0.0, 1.0)[:, :, None]
    c_zenith = np.array([12.0, 13.0, 26.0], dtype=np.float32)[None, None, :]
    c_mid_sky = np.array([34.0, 24.0, 42.0], dtype=np.float32)[None, None, :]
    c_low_sky = np.array([76.0, 46.0, 56.0], dtype=np.float32)[None, None, :]
    sky_rgb = np.where(sky_t < 0.55, c_zenith + (c_mid_sky - c_zenith) * (sky_t / 0.55), c_mid_sky + (c_low_sky - c_mid_sky) * ((sky_t - 0.55) / 0.45))
    # Add soft diagonal warm cloud wisps sampled from far-right outer dusk clouds (x=1520..1860, y=0..260)
    wisp_patch = cv2.resize(sm_np[10:250, 1520:1860], (S, 540), interpolation=cv2.INTER_CUBIC)
    wisp_patch = cv2.GaussianBlur(wisp_patch, (0, 0), sigmaX=18.0, sigmaY=14.0)
    wf = (np.clip(1.0 - np.arange(540, dtype=np.float32) / 540.0, 0.0, 1.0) * 0.40)[:, None, None]
    sky_rgb[:540] = sky_rgb[:540] * (1.0 - wf) + wisp_patch * wf
    right_layer = Image.fromarray(np.clip(sky_rgb, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA")

    # Gently warm overly stark pure-white corona pixels so warm-gold `Things` keeps rich legibility
    sc_r = 0.85
    sm_warm = sm_np.copy()
    lum_sm = sm_warm.mean(axis=2)
    hi_mask = np.clip((lum_sm - 195.0) / 60.0, 0.0, 1.0)[:, :, None]
    warm_target = np.array([252.0, 224.0, 174.0], dtype=np.float32)[None, None, :]
    sm_warm = sm_warm * (1.0 - hi_mask * 0.28) + warm_target * (hi_mask * 0.28)
    sm_scaled = Image.fromarray(np.clip(sm_warm, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA").resize(
        (int(round(1920 * sc_r)), int(round(1080 * sc_r))), Image.Resampling.LANCZOS,
    )
    # Place the SINGLE Total Solar Eclipse disc cleanly at (758, 694) with wide silky top feather!
    rx_off = 758 - int(round(960 * sc_r))
    ry_off = 694 - int(round(288 * sc_r))
    sm_arr = np.asarray(sm_scaled, dtype=np.uint8).copy()
    fade_h = 190
    fu = np.linspace(0.0, 1.0, fade_h, dtype=np.float32)
    fu = fu * fu * (3.0 - 2.0 * fu)  # C1 smoothstep
    sm_arr[:fade_h, :, 3] = np.repeat((fu * 255.0).astype(np.uint8)[:, None], sm_arr.shape[1], axis=1)
    right_layer.alpha_composite(Image.fromarray(sm_arr, mode="RGBA"), (rx_off, ry_off))

    # Diagonal razor-slash mask from (576, 0) to (448, 1024) (dynamic 7.1 deg epic tilt!)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    x_seam = 574.0 + (450.0 - 574.0) * (yy / float(S))
    dist_signed = xx - x_seam
    blend_r = np.clip((dist_signed + 2.5) / 5.0, 0.0, 1.0)[:, :, None]
    la = np.asarray(left_layer.convert("RGB"), dtype=np.float32)
    ra = np.asarray(right_layer.convert("RGB"), dtype=np.float32)
    comp = la * (1.0 - blend_r) + ra * blend_r

    # Rich dark upper vignette behind Slay the SPIRE II / Things logo so tiny 64px/128px/268px thumbs POP!
    top_dark = np.clip(1.0 - yy / 585.0, 0.0, 1.0) ** 1.35
    comp *= (1.0 - 0.54 * top_dark)[:, :, None]
    # Center-logo protective radial shadow pool (preserves bright lower-left whale & lower-right eclipse!)
    cx_l = (xx - S * 0.50) / (S * 0.44)
    cy_l = (yy - S * 0.30) / (S * 0.30)
    logo_pool = np.exp(-1.15 * (cx_l * cx_l + cy_l * cy_l))
    comp *= (1.0 - 0.34 * logo_pool)[:, :, None]
    # Bottom edge darkening behind version plaque (hides stray hero sword tip at very bottom margin)
    bot_dark = np.clip((yy - 825.0) / 165.0, 0.0, 1.0) ** 1.15
    comp *= (1.0 - 0.88 * bot_dark)[:, :, None]

    # Subtle glowing molten-brass diagonal slash seam (brightest in the lower boss-battle zone y=490..875!)
    abs_d = np.abs(dist_signed)
    seam_vis = np.clip((yy - 360.0) / 180.0, 0.14, 1.0) * np.clip((905.0 - yy) / 55.0, 0.0, 1.0)
    glow_wide = np.exp(-(abs_d / 16.0) ** 2) * 0.52 * seam_vis
    glow_core = np.exp(-(abs_d / 2.6) ** 2) * 0.96 * seam_vis
    comp[:, :, 0] += glow_wide * 245 + glow_core * 255
    comp[:, :, 1] += glow_wide * 182 + glow_core * 238
    comp[:, :, 2] += glow_wide * 64 + glow_core * 182

    # Crisp edge vignette
    ex = (xx - S * 0.5) / (S * 0.55)
    ey = (yy - S * 0.5) / (S * 0.55)
    evig = np.clip(1.0 - 0.28 * ((ex * ex + ey * ey) ** 1.8), 0.64, 1.0)[:, :, None]
    canvas = Image.fromarray(np.clip(comp * evig, 0, 255).astype(np.uint8), mode="RGB").convert("RGBA")

    # Ambient golden star dust & sparks along seam
    canvas = add_ambient_particles(canvas, seed=300 if not gold_ii else 301, rgb=GOLD_LIGHT, count=26)

    # Subtle lower-left & lower-right thematic rim glow
    canvas.alpha_composite(make_soft_glow(360, 260, (70, 138, 240), alpha=28), (20, 560))
    canvas.alpha_composite(make_soft_glow(380, 280, (255, 194, 88), alpha=32), (620, 540))

    # Official Slay the SPIRE II / Things logo centered high (y=36..585) — huge legibility at 268px / 128px!
    logo = load_logo(gold_ii=gold_ii)
    lw = 766
    lh = int(round(logo.height * (lw / logo.width)))
    logo_rs = logo.resize((lw, lh), Image.Resampling.LANCZOS)
    # Soft drop shadow under logo so outline pops crisply over both cobalt & golden backgrounds
    la_m = logo_rs.split()[3].filter(ImageFilter.GaussianBlur(radius=14))
    lsh = np.zeros((lh, lw, 4), dtype=np.uint8)
    lsh[:, :, :3] = (4, 5, 10)
    lsh[:, :, 3] = np.clip(np.asarray(la_m, dtype=np.float32) * 0.90, 0, 255).astype(np.uint8)
    lx = (S - lw) // 2
    ly = 34
    canvas.alpha_composite(Image.fromarray(lsh, mode="RGBA"), (lx, ly + 8))
    # Warm gentle gold halo behind Things
    canvas.alpha_composite(make_soft_glow(700, 280, GOLD_MID, alpha=34), (S // 2 - 350, ly + lh // 2 - 40))
    canvas.alpha_composite(logo_rs, (lx, ly))

    # Bottom authentic STS2 dark-slate brass plaque (big, crisp, legible at 268x268!)
    pw, ph = 860, 118
    plaque = make_hover_tip_panel(pw, ph, alpha=0.96)
    pd = ImageDraw.Draw(plaque)
    pd.rounded_rectangle((3, 3, pw - 4, ph - 4), radius=7, outline=(*BRASS_LINE, 185), width=2)

    l1 = render_gold_text("v3.0.0 · 第三幕「征程」", 47, tracking=2.6, stroke=3.0, shadow_offset=(0, 3), shadow_blur=3.5, max_width=pw - 48)
    l2 = render_crisp_text(
        "2 ACTS ◆ 10 BOSSES ◆ 81 EVENTS ◆ 38 POTIONS",
        21, font_path=FONT_EN_BOLD, fill=IVORY_TEXT, stroke=1.8, tracking=1.6, max_width=pw - 44,
    )
    plaque.alpha_composite(l1, ((pw - l1.width) // 2, 13))
    plaque.alpha_composite(l2, ((pw - l2.width) // 2, ph - l2.height - 15))
    # Drop shadow behind plaque
    psh = Image.new("RGBA", (pw + 32, ph + 32), (0, 0, 0, 0))
    ImageDraw.Draw(psh).rounded_rectangle((16, 20, pw + 16, ph + 20), radius=8, fill=(0, 0, 0, 195))
    psh = psh.filter(ImageFilter.GaussianBlur(radius=10))
    px, py = (S - pw) // 2, S - ph - 32
    canvas.alpha_composite(psh, (px - 16, py - 16))
    canvas.alpha_composite(plaque, (px, py))

    # Outer antique-brass triple-bevel frame + authentic corner flourishes
    d = ImageDraw.Draw(canvas)
    d.rectangle((0, 0, S - 1, S - 1), outline=(10, 12, 16, 255), width=10)
    d.rectangle((9, 9, S - 10, S - 10), outline=(*GOLD_MID, 250), width=4)
    d.rectangle((14, 14, S - 15, S - 15), outline=(14, 16, 22, 220), width=2)
    draw_filigree_corners(canvas, 10, 10, S - 20, S - 20, corner_px=54, alpha=0.95)
    return canvas


# ---------------------------------------------------------------------------
# Slide 01: Act III "The Journey" Overview — Dual-Route Map + Dual Rest Sites
# ---------------------------------------------------------------------------
def build_slide_01() -> Image.Image:
    rest_cor = grab_frame_idx(CLIP_REST_CORRIDOR, 200)
    rest_sta = grab_frame_idx(CLIP_REST_STATION, 180)
    canvas = build_dark_backdrop(rest_cor, (18, 14, 28), brighten=0.26, blur=11.0)
    canvas = add_ambient_particles(canvas, seed=101, rgb=GOLD_LIGHT, count=42)
    draw_poster_header(
        canvas,
        "全新第三幕「征程」",
        "ACT III: THE JOURNEY ◆ DUAL-ROUTE ASTROLABE MAP & EXCLUSIVE REST SITES",
        version_pill="v3.0.0 NEW",
    )

    # Left: Tall Live Act 3 Parchment Astrolabe & Coastal Railway Map (top dual-boss + multi-branch tracks!)
    jmap = load_rgba(MAP_JOURNEY)
    # 1367x3055 -> crop top/upper-middle showing Twin Bosses (Imagination Beast & Sun/Moon), cross-bridge & rich S-curve tracks
    map_win = jmap.crop((0, 40, jmap.width, 1960))
    map_crop = cover_crop(map_win, 560, 792, cx_frac=0.50, cy_frac=0.49, zoom=1.02)
    map_crop = ImageEnhance.Contrast(map_crop).enhance(1.06)
    map_badge = make_tag_pill("双线星盘铁道 · 同层跃迁", bg=(24, 34, 48, 236), border=GOLD_MID, text_size=17, h=34)
    draw_framed_panel(
        canvas, map_crop, 52, 170, 560, 792,
        title_zh="双线星盘铁道地图",
        subtitle="CORRIDOR & RAILWAY ◆ A10 DUAL BOSS BRIDGE",
        border_rgb=GOLD_MID,
        top_left_badge=map_badge,
        title_size=30, sub_size=17, with_reticle=True,
    )

    # Right Top: Dual Exclusive Rest Sites (Vulkan live 6-character renders!)
    rw, rh = 599, 424
    sta_badge = make_tag_pill("铁道专属休息处", bg=(22, 42, 62, 236), border=ICE_BLUE, text_rgb=(210, 240, 255), text_size=17, h=34)
    cor_badge = make_tag_pill("走廊专属休息处", bg=(52, 28, 52, 236), border=GOLD_LIGHT, text_rgb=GOLD_LIGHT, text_size=17, h=34)
    draw_framed_panel(
        canvas, cover_crop(rest_sta, rw, rh, cx_frac=0.54, cy_frac=0.53, zoom=1.08),
        640, 170, rw, rh,
        title_zh="海滨候车站",
        subtitle="COASTAL WAYSTATION ◆ 6 CHARACTERS ADAPTED",
        border_rgb=(156, 204, 236),
        top_left_badge=sta_badge,
        title_size=29, sub_size=17,
    )
    draw_framed_panel(
        canvas, cover_crop(rest_cor, rw, rh, cx_frac=0.53, cy_frac=0.52, zoom=1.08),
        640 + rw + 28, 170, rw, rh,
        title_zh="断廊悬空云海台",
        subtitle="CLOUD-SEA BALCONY ◆ DAWN / DUSK / STARLIGHT",
        border_rgb=GOLD_MID,
        top_left_badge=cor_badge,
        title_size=29, sub_size=17,
    )

    # Right Middle: 3 Authentic Slate Feature Highlight Cards
    feats = [
        ("双线独立路由", "DUAL ENCOUNTER POOLS", (130, 206, 244), "拱窗走廊与三支线海滨铁道独立抽取\n专属常规、精英与奇遇池，支持横路跃迁"),
        ("31 种可破坏陈设", "DESTRUCTIBLE PROPS", (245, 198, 92), "击碎走廊名画与铁道设施掉落\n能量核、钱袋、药水与回复拾取物"),
        ("武装列车与海域奇观", "ARMED TRAIN & WONDERS", (236, 134, 112), "5 节可瞄准平行武装车厢炮塔\n11 种海上稀有奇景 · 3 项新火堆动作"),
    ]
    fw, fh, fg = 392, 184, 25
    fy = 618
    for i, (fzh, fen, accent, fbody) in enumerate(feats):
        fx = 640 + i * (fw + fg)
        card = make_hover_tip_panel(fw, fh, alpha=0.95)
        cd = ImageDraw.Draw(card)
        cd.rectangle((6, 18, 12, fh - 18), fill=(*accent, 235))
        cd.rounded_rectangle((3, 3, fw - 4, fh - 4), radius=6, outline=(*accent, 110), width=1)
        t_s = render_gold_text(fzh, 27, tracking=1.4, stroke=2.2, max_width=fw - 42)
        e_s = render_crisp_text(fen, 16, font_path=FONT_EN_BOLD, fill=accent, stroke=1.3, tracking=1.3, max_width=fw - 42)
        card.alpha_composite(t_s, (28, 22))
        card.alpha_composite(e_s, (28, 60))
        lines = fbody.split("\n")
        for li, ln in enumerate(lines):
            ls = render_crisp_text(ln, 19, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.4, tracking=0.5, max_width=fw - 42)
            card.alpha_composite(ls, (28, 96 + li * 31))
        canvas.alpha_composite(card, (fx, fy))

    # Right Bottom: Grand v3.0.0 Mod Volume Bar (7 golden metric pedestals)
    mw, mh = 1226, 136
    mbar = make_hover_tip_panel(mw, mh, alpha=0.96)
    md = ImageDraw.Draw(mbar)
    md.rounded_rectangle((3, 3, mw - 4, mh - 4), radius=7, outline=(*GOLD_MID, 185), width=2)
    stats = [
        ("2", "完整章节", "+1 征程"),
        ("10", "原创首领", "+2 终局"),
        ("58", "战斗遭遇", "+25 新增"),
        ("81", "奇遇事件", "+43 新增"),
        ("63", "特色卡牌", "+52 新增"),
        ("38", "原创药水", "含 12 款特调"),
        ("38", "模组遗物", "+23 新增"),
    ]
    cell_w = (mw - 28) / len(stats)
    for idx, (num, lbl, delta) in enumerate(stats):
        cx = int(14 + (idx + 0.5) * cell_w)
        if idx > 0:
            sx = int(14 + idx * cell_w)
            md.line([(sx, 26), (sx, mh - 26)], fill=(*BRASS_LINE, 75), width=1)
        ns = render_gold_text(num, 48, font_path=FONT_EN_BOLD, tracking=1.2, stroke=2.8)
        ls = render_crisp_text(lbl, 20, font_path=FONT_ZH_BOLD, fill=IVORY_TEXT, stroke=1.5)
        ds = render_crisp_text(delta, 15, font_path=FONT_ZH_MED, fill=ICE_BLUE, stroke=1.2)
        mbar.alpha_composite(ns, (cx - ns.width // 2, 12))
        mbar.alpha_composite(ls, (cx - ls.width // 2, 70))
        mbar.alpha_composite(ds, (cx - ds.width // 2, 100))
    canvas.alpha_composite(mbar, (640, 826))

    draw_bottom_ribbon(canvas, "与荣耀并列第三幕候选 ◆ 内置「必定进入征程」开关 ◆ 兼容 ActLikeIt2 与主流角色模组")
    return canvas


# ---------------------------------------------------------------------------
# Slide 02: Boss I — Beast of Imagination (8 Artistic Worlds & Realism)
# ---------------------------------------------------------------------------
def build_slide_02() -> Image.Image:
    starry = grab_frame_idx(CLIP_IB, 205)
    realism = grab_frame_idx(CLIP_IB, 895)
    canvas = build_dark_backdrop(starry, (10, 16, 36), brighten=0.28, blur=10.0)
    canvas = add_ambient_particles(canvas, seed=102, rgb=(168, 204, 255), count=40)
    draw_poster_header(
        canvas,
        "终局首领 · 想象之兽",
        "CORRIDOR FINALE ◆ BEAST OF IMAGINATION ◆ 8 ARTISTIC WORLDS",
        version_pill="NEW BOSS I",
    )

    # Top Hero Diptych: Starry Night (Left) vs 35mm Realism (Right)
    hw, hh = 896, 382
    ib_icon = make_boss_icon_badge("imagination_beast", 62, highlight=True)
    b_left = make_tag_pill("走廊终局 · 星夜开场", bg=(20, 38, 82, 238), border=GOLD_MID, text_size=17, h=34)
    b_right = make_tag_pill("压轴终幕 · ≤50% HP 触发", bg=(34, 42, 48, 240), border=(220, 228, 236), text_rgb=(240, 246, 252), text_size=17, h=34)
    draw_framed_panel(
        canvas, cover_crop(starry, hw, hh, cx_frac=0.56, cy_frac=0.47, zoom=1.08),
        52, 168, hw, hh,
        title_zh="星夜之兽",
        subtitle="STARRY NIGHT ◆ 开场三回合涂抹腐蚀长廊 · 专属折磨「涂鸦」",
        subtitle_font=FONT_ZH_MED,
        border_rgb=(112, 174, 245),
        top_left_badge=b_left,
        title_size=34, sub_size=18, with_reticle=True,
    )
    draw_framed_panel(
        canvas, cover_crop(realism, hw, hh, cx_frac=0.54, cy_frac=0.48, zoom=1.06),
        52 + hw + 24, 168, hw, hh,
        title_zh="现实之兽",
        subtitle="BEAST OF REALISM ◆ 六叶快门破壁 ·「祛魅」回归纯粹对决",
        subtitle_font=FONT_ZH_MED,
        border_rgb=(210, 222, 232),
        top_left_badge=b_right,
        top_right_badge=ib_icon,
        title_size=34, sub_size=18, with_reticle=True,
    )

    # Artistic circular 6-blade SLR shutter medallion bridging Starry <-> Realism!
    shut_raw = grab_frame_idx(CLIP_IB, 598)
    # Center dead-on the glowing hexagonal optical shutter opening inside the whale body
    shut_sq = cover_crop(shut_raw, 128, 128, cx_frac=0.655, cy_frac=0.455, zoom=2.35)
    med_s = 138
    med = Image.new("RGBA", (med_s, med_s), (0, 0, 0, 0))
    m_mask = Image.new("L", (128, 128), 0)
    ImageDraw.Draw(m_mask).ellipse((0, 0, 127, 127), fill=255)
    md = ImageDraw.Draw(med)
    md.ellipse((0, 0, med_s - 1, med_s - 1), fill=(10, 12, 16, 255))
    md.ellipse((2, 2, med_s - 3, med_s - 3), outline=(*GOLD_LIGHT, 250), width=3)
    shut_sq.putalpha(m_mask)
    med.alpha_composite(shut_sq, (5, 5))
    canvas.alpha_composite(make_soft_glow(190, 190, GOLD_LIGHT, alpha=70), (W // 2 - 95, 168 + hh // 2 - 95))
    canvas.alpha_composite(med, (W // 2 - med_s // 2, 168 + hh // 2 - med_s // 2))

    # Middle Row: Other 6 Artistic Worlds (1x6 crisp showcase!)
    worlds = [
        (290, "水墨之兽", "泼墨长卷 · 留白", (202, 206, 202), 0.65),
        (355, "拼贴之兽", "剪报戏台 · 拼贴", (214, 184, 134), 0.62),
        (420, "立体之兽", "立体解构 · 撕牌", (234, 164, 92), 0.64),
        (465, "千禧之兽", "晶澈碧海 · 纯净", (102, 218, 224), 0.62),
        (505, "极繁之兽", "鎏金珍奇 · 提纯", (236, 194, 96), 0.62),
        (565, "字符之兽", "曲面终端 · 字符化", (84, 214, 184), 0.62),
    ]
    ww, wh, wg = 286, 220, 20
    wy = 572
    for i, (fi, wzh, wsub, bcol, cxf) in enumerate(worlds):
        frm = grab_frame_idx(CLIP_IB, fi)
        crop = cover_crop(frm, ww, wh, cx_frac=cxf, cy_frac=0.49, zoom=1.22)
        draw_framed_panel(
            canvas, crop, 52 + i * (ww + wg), wy, ww, wh,
            title_zh=wzh, subtitle=wsub, subtitle_font=FONT_ZH_MED,
            border_rgb=bcol, title_size=25, sub_size=16,
        )

    # Bottom Row: 5-step Live Progression Strip (0% -> 33% -> 66% -> Ink Wave -> Lens Aperture)
    steps = [
        (15, "0% · 洁净石廊"),
        (70, "33% · 星夜初染"),
        (125, "66% · 油彩蔓延"),
        (250, "实时墨浪径向重绘"),
        (610, "光学快门破壁入现"),
    ]
    sw, sh, sg = 347, 146, 20
    sy = 814
    for i, (fi, slbl) in enumerate(steps):
        frm = grab_frame_idx(CLIP_IB, fi)
        crop = cover_crop(frm, sw, sh, cx_frac=0.55, cy_frac=0.46, zoom=1.05)
        draw_framed_panel(
            canvas, crop, 52 + i * (sw + sg), sy, sw, sh,
            title_zh=slbl, border_rgb=(176, 154, 102), title_size=19, center_caption=True, grad_strength=220,
        )
        if i < len(steps) - 1:
            # Tiny golden chevron between strip frames
            ax = 52 + (i + 1) * sw + i * sg + sg // 2
            ay = sy + sh // 2
            d = ImageDraw.Draw(canvas)
            pts = [(ax - 6, ay - 9), (ax + 7, ay), (ax - 6, ay + 9)]
            d.polygon(pts, fill=(*GOLD_LIGHT, 240), outline=(*GOLD_STROKE, 255))

    draw_bottom_ribbon(canvas, "八大艺术世界实时径向重绘 ◆ 七种专属手牌折磨 ◆ 专属交响战曲与大梦初醒倒叙终幕")
    return canvas


# ---------------------------------------------------------------------------
# Slide 03: Boss II — Sun, Moon & Unfinished #A????: Solunar
# ---------------------------------------------------------------------------
def build_slide_03() -> Image.Image:
    moon = grab_frame_idx(CLIP_SM1, 300)
    sun = grab_frame_idx(CLIP_SM2, 360)
    eclipse = grab_frame_idx(CLIP_SM3, 720)

    canvas = build_dark_backdrop(eclipse, (28, 14, 20), brighten=0.25, blur=12.0)
    canvas = add_ambient_particles(canvas, seed=103, rgb=(255, 206, 120), count=46)
    draw_poster_header(
        canvas,
        "终局首领 · 日 · 月 · 明",
        "RAILWAY FINALE ◆ MASTERPIECES #A0002 & #A0003 → SOLUNAR",
        version_pill="NEW BOSS II",
    )

    # Left Column: Stacked Phase I (Moon) & Phase II (Sun)
    lw, lh = 716, 382
    b_m = make_tag_pill("阶段 I · PHASE I", bg=(20, 38, 68, 240), border=ICE_BLUE, text_rgb=(210, 240, 255), text_size=17, h=34)
    b_s = make_tag_pill("阶段 II · PHASE II", bg=(96, 48, 14, 240), border=(255, 208, 108), text_rgb=(255, 240, 198), text_size=17, h=34)
    draw_framed_panel(
        canvas, cover_crop(moon, lw, lh, cx_frac=0.50, cy_frac=0.45, zoom=1.08),
        52, 170, lw, lh,
        title_zh="杰作 #A0003 月",
        subtitle="潮汐漫灌 ◆ 巨月悬海 · 手牌「冻结」",
        subtitle_font=FONT_ZH_MED,
        border_rgb=(140, 198, 244),
        top_left_badge=b_m,
        title_size=32, sub_size=18,
    )
    draw_framed_panel(
        canvas, cover_crop(sun, lw, lh, cx_frac=0.50, cy_frac=0.45, zoom=1.08),
        52, 170 + lh + 28, lw, lh,
        title_zh="杰作 #A0002 日",
        subtitle="日冕积热 ◆ 烈阳升腾 · 手牌「着火」",
        subtitle_font=FONT_ZH_MED,
        border_rgb=(248, 182, 74),
        top_left_badge=b_s,
        title_size=32, sub_size=18,
    )
    # Dawn intermission pill straddling the gap between Moon & Sun!
    dawn_pill = make_tag_pill("▼  击破后进入「拂晓喘息」· 1 回合无怪喘息  ▼", bg=(34, 28, 42, 245), border=GOLD_LIGHT, text_size=16, h=30)
    canvas.alpha_composite(dawn_pill, (52 + (lw - dawn_pill.width) // 2, 170 + lh + 14 - dawn_pill.height // 2))

    # Right Grand Hero: Phase III — Unfinished #A????: Solunar (Total Solar Eclipse + Diamond Ring, pole-free!)
    rw, rh = 1076, 792
    ec_enh = ImageEnhance.Contrast(ImageEnhance.Color(eclipse).enhance(1.12)).enhance(1.06)
    ec_crop = cover_crop(ec_enh, rw, rh, cx_frac=0.49, cy_frac=0.48, zoom=1.04)
    b_e = make_tag_pill("阶段 III · 双星合朔终章", bg=(72, 24, 28, 242), border=GOLD_LIGHT, text_size=18, h=36)
    sm_icon = make_boss_icon_badge("sun_and_moon", 72, highlight=True)
    draw_framed_panel(
        canvas, ec_crop,
        792, 170, rw, rh,
        title_zh="未竟之作 #A???? 明",
        subtitle="UNFINISHED #A????: SOLUNAR ◆ 日全食合朔 · 钻石环 · 手牌「燃蚀」",
        subtitle_font=FONT_ZH_MED,
        border_rgb=GOLD_LIGHT,
        top_left_badge=b_e,
        top_right_badge=sm_icon,
        title_size=42, sub_size=20, with_reticle=True,
    )

    # Bottom-right crisp inset tucked cleanly in empty lower-right rail margin (zero overlap with Ironclad!)
    contact = cover_crop(grab_frame_idx(CLIP_SM3, 300), 240, 134, cx_frac=0.50, cy_frac=0.28, zoom=1.45)
    draw_framed_panel(
        canvas, contact, 792 + rw - 258, 170 + rh - 152, 240, 134,
        title_zh="合朔初亏瞬间", border_rgb=(245, 200, 112), title_size=17, center_caption=True, grad_strength=205,
    )

    draw_bottom_ribbon(canvas, "海滨铁道三阶段连战首领 ◆ 三段演进专属战曲 ◆ 击破后触发五拍双星解缚破晓终幕")
    return canvas


# ---------------------------------------------------------------------------
# Slide 04: All 10 Custom Bosses Pantheon (2x5 Balanced Grid)
# ---------------------------------------------------------------------------
def build_slide_04() -> Image.Image:
    canvas = build_dark_backdrop(MOD / "images/rooms/hollow_grotto_ember/hollow_grotto_ember_00.png", (22, 12, 16), brighten=0.28, blur=9.0)
    canvas = add_ambient_particles(canvas, seed=104, rgb=(255, 198, 108), count=44)
    draw_poster_header(
        canvas,
        "10 位原创首领 · 全员专属战曲",
        "10 CUSTOM BOSSES ◆ DEDICATED BATTLE THEMES & DREAD DOMINIONS",
    )

    fog_raw = ImageEnhance.Contrast(ImageEnhance.Brightness(grab_frame_sec(V6_MP4, 1.0)).enhance(1.30)).enhance(1.08)
    slug_raw = grab_frame_sec(V6_MP4, 15.2).crop((760, 130, 1885, 845))
    slug_raw = ImageEnhance.Contrast(ImageEnhance.Brightness(slug_raw).enhance(1.24)).enhance(1.10)

    boss_specs = [
        (grab_frame_idx(CLIP_IB, 205), 0.65, 0.47, 1.18, "想象之兽", "BEAST OF IMAGINATION", "imagination_beast", True, "第三幕 · 征程"),
        (grab_frame_idx(CLIP_SM3, 720), 0.50, 0.36, 1.12, "日 · 月 · 明", "SUN, MOON & SOLUNAR", "sun_and_moon", True, "第三幕 · 征程"),
        (grab_frame_sec(PROMO / "renders/bosses/abyssal_inkmaw.mp4", 10.80), 0.50, 0.46, 1.08, "渊墨巨蛸", "ABYSSAL INKMAW", "abyssal_inkmaw", False, "第二幕 · 深处"),
        (grab_frame_sec(PROMO / "renders/bosses/tower_showcase.mp4", 1.69), 0.50, 0.46, 1.22, "人面塔", "THE VISAGE TOWER", "human_face_tower", False, "第二幕 · 深处"),
        (grab_frame_sec(PROMO / "renders/bosses/cavegod_v2.mp4", 4.45), 0.50, 0.46, 1.10, "活体巨岩", "LIVING MEGALITH", "cave_god", False, "巢穴 / 深处"),
        (grab_frame_sec(PROMO / "renders/bosses/bowlbug_v2.mp4", 2.25), 0.68, 0.54, 1.08, "盛碗虫族母", "BOWLBUG PROGENITOR", "bowlbug_progenitor", False, "第二幕 · 巢穴"),
        (grab_frame_sec(PROMO / "renders/bosses/scale_beetle_v2.mp4", 2.90), 0.57, 0.54, 1.08, "放缩巨甲虫", "SCALE BEETLE", "scale_beetle", False, "第一幕 · 密林"),
        (grab_frame_sec(PROMO / "renders/bosses/the_legacy_v2.mp4", 2.00), 0.56, 0.56, 1.26, "腐化之遗", "THE LEGACY", "the_legacy", False, "第一幕 · 暗港"),
        (slug_raw, 0.50, 0.52, 1.06, "墓潮蛞蝓", "GRAVETIDE SLUG", "gravetide_slug", False, "第一幕 · 暗港"),
        (fog_raw, 0.58, 0.50, 1.18, "始源雾菇", "ORIGIN FOGMOG", "origin_fogmog", False, "第一幕 · 密林"),
    ]

    cw, ch = 346, 376
    gx, gy = 21, 30
    ox, oy = 53, 174
    new_pill = make_tag_pill("NEW", bg=(136, 34, 34, 242), border=GOLD_LIGHT, text_size=16, pad_x=10, h=28)

    for idx, (im, cxf, cyf, zm, zh, en, ikey, is_new, act_tag) in enumerate(boss_specs):
        col, row = idx % 5, idx // 5
        crop = cover_crop(im, cw, ch, cx_frac=cxf, cy_frac=cyf, zoom=zm)
        badge = make_boss_icon_badge(ikey, 54, highlight=is_new)
        tl = new_pill if is_new else make_tag_pill(act_tag, bg=(14, 20, 28, 210), border=(152, 134, 92), text_rgb=(220, 212, 192), text_size=14, pad_x=9, h=26)
        draw_framed_panel(
            canvas, crop, ox + col * (cw + gx), oy + row * (ch + gy), cw, ch,
            title_zh=zh, subtitle=en,
            border_rgb=GOLD_LIGHT if is_new else (182, 152, 86),
            top_left_badge=tl,
            top_right_badge=badge,
            title_size=28, sub_size=16,
        )

    draw_bottom_ribbon(
        canvas,
        "全部 10 位首领均配独立战曲与专属动态演出 ◆ 全面适配恐惧模式 Dominion 支配与单怪 50%–300% 数值调节",
        icon=make_sts2_music_icon(32),
    )
    return canvas


# ---------------------------------------------------------------------------
# Slide 05: New Elites & Cross-Act Encounters (+25 Live Battles)
# ---------------------------------------------------------------------------
def build_slide_05() -> Image.Image:
    galleon = load_rgba(MONSTERS_DIR / "corsair_galleon/f_018.png")
    vakuu = load_rgba(MONSTERS_DIR / "vakuu_remnant/f_018.png")
    eclipse_d = load_rgba(MONSTERS_DIR / "eclipse_devourer/f_018.png")
    furnace = load_rgba(MONSTERS_DIR / "coalbelly_furnace/f_018.png")
    brake = load_rgba(MONSTERS_DIR / "brake_fiend/f_018.png")
    tome = load_rgba(MONSTERS_DIR / "greedy_tome/f_018.png")
    portrait = load_rgba(MONSTERS_DIR / "unframed_portrait/f_012.png")
    moth = load_rgba(MONSTERS_DIR / "bloodwing_moth/f_012.png")

    canvas = build_dark_backdrop(eclipse_d, (16, 14, 26), brighten=0.25, blur=10.0)
    canvas = add_ambient_particles(canvas, seed=105, rgb=(244, 196, 108), count=38)
    draw_poster_header(
        canvas,
        "全新精英与跨章遭遇",
        "25 NEW ENCOUNTERS ◆ CORRIDOR, RAILWAY, LIBRARY & OVERGROWTH",
        version_pill="+25 BATTLES",
    )

    # Top Row: 3 Wide Hero Elites (1.55:1 cinematic framing!)
    top_specs = [
        (galleon, 0.52, 0.50, 1.06, "铁帆海盗船", "铁道精英 ◆ 滑索跳帮与沉没终幕", "征程 · 铁道精英", (130, 198, 240)),
        (vakuu, 0.54, 0.52, 1.08, "我（瓦库之余孽）", "书库精英 ◆ 反客为主操控 28 张敌方指令牌", "征程 · 书库精英", (212, 162, 246)),
        (eclipse_d, 0.54, 0.49, 1.08, "衔日食影兽", "长廊精英 ◆ 五回合实时日食压迫", "征程 · 长廊精英", GOLD_LIGHT),
    ]
    tw, th, tg = 589, 384, 24
    for i, (im, cxf, cyf, zm, zh, sub, tag, col) in enumerate(top_specs):
        pill = make_tag_pill(tag, bg=(24, 24, 38, 232), border=col, text_rgb=col, text_size=16, h=30)
        draw_framed_panel(
            canvas, cover_crop(im, tw, th, cx_frac=cxf, cy_frac=cyf, zoom=zm),
            52 + i * (tw + tg), 172, tw, th,
            title_zh=zh, subtitle=sub, subtitle_font=FONT_ZH_MED,
            border_rgb=col, top_left_badge=pill, title_size=30, sub_size=17, with_reticle=(i == 1),
        )

    # Bottom Row: 5 Crisp Diverse Elites & Regulars (incl. Act 1 密林!)
    bot_specs = [
        (furnace, 0.58, 0.51, 1.12, "燃煤胃炉", "过压爆膛击晕", "铁道精英", (245, 162, 74)),
        (brake, 0.62, 0.51, 1.16, "司闸鬼", "五档车速红线急刹", "铁道精英", (154, 206, 238)),
        (tome, 0.66, 0.50, 1.24, "贪婪巨著", "吞噬每第 13 张牌", "书库精英", (214, 178, 114)),
        (portrait, 0.70, 0.50, 1.06, "越框肖像画", "破框而出双画联手", "长廊常规", (236, 146, 134)),
        (moth, 0.68, 0.46, 1.22, "血翼悬蛾", "密林倒悬三部曲", "第一幕 · 密林", (128, 214, 144)),
    ]
    bw, bh, bg = 346, 368, 21
    for i, (im, cxf, cyf, zm, zh, sub, tag, col) in enumerate(bot_specs):
        pill = make_tag_pill(tag, bg=(18, 22, 28, 228), border=col, text_rgb=col, text_size=15, pad_x=10, h=28)
        draw_framed_panel(
            canvas, cover_crop(im, bw, bh, cx_frac=cxf, cy_frac=cyf, zoom=zm),
            53 + i * (bw + bg), 584, bw, bh,
            title_zh=zh, subtitle=sub, subtitle_font=FONT_ZH_MED,
            border_rgb=col, top_left_badge=pill, title_size=26, sub_size=17,
        )

    draw_bottom_ribbon(canvas, "第三幕 21 组双线遭遇 + 第一幕「密林」倒悬三部曲 + 黄金甲虫 ◆ 全模组累计 58 组战斗遭遇")
    return canvas


# ---------------------------------------------------------------------------
# Slide 06: Five Playable Co-op Minigames (Crisp Supersampled Typography Remaster)
# ---------------------------------------------------------------------------
def build_slide_06() -> Image.Image:
    canvas = build_dark_backdrop(MOD / "images/rooms/cave_riverbend/cave_riverbend_00.png", (10, 22, 26), brighten=0.28, blur=8.0)
    canvas = add_ambient_particles(canvas, seed=106, rgb=GOLD_MID, count=36)
    draw_poster_header(
        canvas,
        "五大互动联机小游戏",
        "FIVE PLAYABLE MINIGAMES ◆ SOLO, CO-OP SCRAMBLE & TOUCH READY",
        version_pill="全 5 款触屏适配",
    )

    caul = grab_frame_sec(PROMO / "renders/minigames/mg_bronze_cauldron.mp4", 2.85).crop((240, 88, 1345, 995))
    caul_crop = cover_crop(caul, 932, 780, cx_frac=0.50, cy_frac=0.50, zoom=1.02)
    coop_badge = make_tag_pill("多人联机实时争抢 · CO-OP", bg=(96, 30, 32, 240), border=GOLD_LIGHT, text_size=19, pad_x=18, h=40)
    draw_framed_panel(
        canvas, caul_crop, 52, 174, 932, 780,
        title_zh="铜鼎争宝",
        subtitle="BRONZE TRIPOD SCRAMBLE ◆ 4-PLAYER LIVE SWIRL GRAB",
        top_right_badge=coop_badge,
        title_size=40, sub_size=19, with_reticle=True,
    )

    cards = [
        ("mg_bilge_mines.mp4", 3.55, (295, 88, 1245, 975), 0.50, 0.49, 1.03, "暗渠货栅", "BILGE GRATE ◆ 6x6 MINESWEEPER"),
        ("mg_moss_rune_loom.mp4", 2.80, (315, 88, 1255, 975), 0.50, 0.50, 1.03, "古藤刻痕盘", "RUNE LOOM ◆ 4x4 RUNE MATCH"),
        ("mg_clam_claw.mp4", 2.15, (305, 88, 1245, 975), 0.50, 0.50, 1.03, "蚌口夹珍", "CLAM CLAW ◆ TIMED CLAW GRAB"),
        ("mg_forest_plinko.mp4", 2.55, (315, 88, 1255, 975), 0.50, 0.50, 1.03, "古林落籽盘", "PLINKO ◆ ANCIENT SEED DROP"),
    ]
    cw, ch = 424, 376
    gx, gy = 26, 28
    ox, oy = 1012, 174
    for idx, (fname, sec, box, cxf, cyf, zm, zh, en) in enumerate(cards):
        col, row = idx % 2, idx // 2
        frm = grab_frame_sec(PROMO / "renders/minigames" / fname, sec).crop(box)
        draw_framed_panel(
            canvas, cover_crop(frm, cw, ch, cx_frac=cxf, cy_frac=cyf, zoom=zm),
            ox + col * (cw + gx), oy + row * (ch + gy), cw, ch,
            title_zh=zh, subtitle=en,
            title_size=28, sub_size=17,
        )

    draw_bottom_ribbon(canvas, "独立原版风味交互界面 ◆ 支持单人游玩、多人实时同步结算、专属音效与移动端触控")
    return canvas


# ---------------------------------------------------------------------------
# Slide 07: 81 Hand-Painted Events Gallery (+43 New in v3.0.0)
# ---------------------------------------------------------------------------
def build_slide_07() -> Image.Image:
    bg_p = MOD / "images/events/things_starlight_bar_car.png"
    canvas = build_dark_backdrop(bg_p, (10, 13, 24), brighten=0.22, blur=10.0)
    canvas = add_ambient_particles(canvas, seed=107, rgb=GOLD_LIGHT, count=42)
    draw_poster_header(
        canvas,
        "81 项跨章节奇遇事件",
        "81 HAND-PAINTED EVENTS ◆ 43 BRAND-NEW IN v3.0.0",
        version_pill="+43 NEW",
    )

    new_s = make_tag_pill("NEW", bg=(132, 34, 34, 238), border=GOLD_LIGHT, text_size=14, pad_x=8, h=24)

    # Left 2 Grand Hero Events (using measured lit-diorama center coords!)
    heroes = [
        ("things_starlight_bar_car.png", 0.29, 0.52, 1.56, "星海吧台", "THE STARLIGHT BAR ◆ 12 款特调鸡尾酒", True),
        ("things_three_lying_crows.png", 0.29, 0.50, 1.50, "三只说谎的乌鸦", "THREE LYING CROWS ◆ 648 道逻辑谜题", True),
    ]
    hw, hh = 612, 376
    for i, (fn, cxf, cyf, zm, zh, sub, is_new) in enumerate(heroes):
        ev = load_rgba(MOD / "images/events" / fn)
        crop = cover_crop(ev, hw, hh, cx_frac=cxf, cy_frac=cyf, zoom=zm)
        draw_framed_panel(
            canvas, crop, 52, 174 + i * (hh + 28), hw, hh,
            title_zh=zh, subtitle=sub, subtitle_font=FONT_ZH_MED,
            border_rgb=GOLD_LIGHT, top_left_badge=make_tag_pill("NEW · v3.0.0", bg=(132, 34, 34, 240), border=GOLD_LIGHT, text_size=15, pad_x=11, h=28),
            title_size=33, sub_size=18, with_reticle=(i == 0),
        )

    # Right 3x3 Curated Star Events (7 brand-new v3 + 2 iconic favorites)
    grid_evs = [
        ("things_rotating_bindery.png", 0.30, 0.51, 1.62, "旋转装订台", "THE ROTATING BINDERY", True),
        ("things_sea_signal_switchbox.png", 0.28, 0.51, 1.58, "海上信号楼", "SEA-SIGNAL TOWER", True),
        ("things_silent_banquet.png", 0.31, 0.46, 1.56, "沉默宴桌 · 联机", "THE SILENT BANQUET", True),
        ("things_half_starry_night.png", 0.31, 0.49, 1.68, "半幅星夜", "HALF STARRY NIGHT", True),
        ("things_philosopher_stone_event.png", 0.30, 0.52, 1.56, "贤者之石", "PHILOSOPHER'S STONE", True),
        ("things_backward_clock.png", 0.30, 0.49, 1.66, "倒走的挂钟", "THE BACKWARD CLOCK", True),
        ("things_diving_bell.png", 0.31, 0.49, 1.54, "潜水钟", "DIVING BELL", True),
        ("things_lending_vine.png", 0.30, 0.50, 1.50, "借牌老藤", "THE LENDING VINE", False),
        ("things_scales_of_vanity.png", 0.35, 0.43, 1.48, "虚荣天平", "SCALES OF VANITY", False),
    ]
    gw, gh = 376, 244
    gap_x, gap_y = 24, 24
    ox, oy = 692, 174
    for idx, (fn, cxf, cyf, zm, zh, en, is_new) in enumerate(grid_evs):
        col, row = idx % 3, idx // 3
        ev = load_rgba(MOD / "images/events" / fn)
        crop = cover_crop(ev, gw, gh, cx_frac=cxf, cy_frac=cyf, zoom=zm)
        draw_framed_panel(
            canvas, crop, ox + col * (gw + gap_x), oy + row * (gh + gap_y), gw, gh,
            title_zh=zh, subtitle=en,
            border_rgb=GOLD_MID if is_new else (168, 146, 98),
            top_right_badge=new_s if is_new else None,
            title_size=24, sub_size=16,
        )

    draw_bottom_ribbon(canvas, "覆盖密林 / 暗港 / 巢穴 / 深处 / 荣耀 / 征程全六区 ◆ 新增 43 项奇遇 · 全部 81 项双语文案精修")
    return canvas


# ---------------------------------------------------------------------------
# Slide 08: 38 Potions · 63 Cards · 38 Relics · 9 Enchantments
# ---------------------------------------------------------------------------
def build_slide_08() -> Image.Image:
    canvas = build_dark_backdrop(MOD / "images/rooms/hollow_grotto_violet/hollow_grotto_violet_00.png", (18, 13, 28), brighten=0.28, blur=9.0)
    canvas = add_ambient_particles(canvas, seed=108, rgb=(220, 176, 255), count=40)
    draw_poster_header(
        canvas,
        "药水 · 秘牌 · 遗物与附魔",
        "38 POTIONS ◆ 63 CARDS ◆ 38 RELICS ◆ 9 ENCHANTMENTS",
    )

    # --- TOP-LEFT: 38 Original Potions Apothecary Shelf + Native hover_tip Spotlight ---
    px, py, pw, ph = 52, 170, 840, 424
    pot_box = make_hover_tip_panel(pw, ph, alpha=0.95)
    pd = ImageDraw.Draw(pot_box)
    pd.rounded_rectangle((3, 3, pw - 4, ph - 4), radius=7, outline=(*GOLD_MID, 165), width=2)
    pt_zh = render_gold_text("38 瓶原创药水", 28, tracking=1.6, stroke=2.2)
    pt_sub = render_crisp_text("25 池药水 ◆ 13 事件特调", 17, font_path=FONT_ZH_MED, fill=ICE_BLUE, stroke=1.3)
    pot_box.alpha_composite(pt_zh, (26, 16))
    pot_box.alpha_composite(pt_sub, (26 + pt_zh.width + 16, 25))
    pot_box.alpha_composite(make_tag_pill("NEW +38", bg=(132, 34, 34, 240), border=GOLD_LIGHT, text_size=14, pad_x=10, h=25), (pw - 118, 21))

    potion_slugs = [
        "things_merchants_rebate", "things_tetra_core_plasma", "things_clarifying_tonic", "things_venom_catalyst",
        "things_prism_phial", "things_negentropy", "things_starlight_quench", "things_cinder_jar", "things_supercoolant",
        "things_hearthside_brew", "things_quicksilver_drop", "things_starforge_grit", "things_sealing_wax",
        "things_sovereign_polish", "things_porcelain_seal", "things_cocktail_absinthe_ice", "things_cocktail_gin_honey", "things_cocktail_rum_chili",
    ]
    glow_colors = [(255, 206, 92), (108, 214, 255), (170, 244, 210), (144, 232, 118), (222, 160, 255), (255, 134, 118)]
    for i, slug in enumerate(potion_slugs):
        col, row = i % 9, i // 9
        bx = 26 + col * 88
        by = 66 + row * 94
        if col == 0:
            # Subtle dark-brass apothecary shelf ledge line
            sy = by + 76
            pd.line([(24, sy), (pw - 24, sy)], fill=(*BRASS_LINE, 85), width=2)
        gc = glow_colors[i % len(glow_colors)]
        pot_box.alpha_composite(make_soft_glow(88, 88, gc, alpha=58, power=2.0), (bx - 2, by - 2))
        pim = load_rgba(MOD / f"images/potions/large/{slug}.png").resize((76, 76), Image.Resampling.LANCZOS)
        # Drop shadow under bottle
        p_a = pim.split()[3].filter(ImageFilter.GaussianBlur(radius=4))
        psh = np.zeros((76, 76, 4), dtype=np.uint8)
        psh[:, :, 3] = (np.asarray(p_a, dtype=np.float32) * 0.72).astype(np.uint8)
        pot_box.alpha_composite(Image.fromarray(psh, mode="RGBA"), (bx + 4, by + 6))
        pot_box.alpha_composite(pim, (bx + 4, by + 2))

    # Native hover_tip mini-spotlight cards at bottom of Potion Box
    spots = [
        ("things_merchants_rebate", "商契半价酿", "非战斗直投商人\n下件商品降价 50%", (255, 208, 96)),
        ("things_tetra_core_plasma", "超荷四象浆", "依次生成闪电、冰霜、\n黑暗与等离子充能球", (118, 218, 255)),
    ]
    for si, (slug, szh, sdesc, scol) in enumerate(spots):
        sw, sh = 386, 134
        sx = 26 + si * 402
        sy = 268
        sp = make_hover_tip_panel(sw, sh, alpha=0.98)
        ImageDraw.Draw(sp).rounded_rectangle((2, 2, sw - 3, sh - 3), radius=6, outline=(*scol, 155), width=1)
        sp.alpha_composite(make_soft_glow(110, 110, scol, alpha=72), (6, 12))
        bottle = load_rgba(MOD / f"images/potions/large/{slug}.png").resize((92, 92), Image.Resampling.LANCZOS)
        sp.alpha_composite(bottle, (16, 20))
        sp.alpha_composite(render_gold_text(szh, 24, tracking=1.2, stroke=2.0), (118, 18))
        for li, ln in enumerate(sdesc.split("\n")):
            sp.alpha_composite(render_crisp_text(ln, 18, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.3), (118, 56 + li * 28))
        pot_box.alpha_composite(sp, (sx, sy))
    canvas.alpha_composite(pot_box, (px, py))

    # --- TOP-RIGHT: 63 Cards Authentic Rendered Fan (v3.0.0 updated stats, ZERO removed 追忆!) ---
    cx_p, cy_p, cw_p, ch_p = 914, 170, 954, 424
    card_box = make_hover_tip_panel(cw_p, ch_p, alpha=0.90)
    ImageDraw.Draw(card_box).rounded_rectangle((3, 3, cw_p - 4, ch_p - 4), radius=7, outline=(*GOLD_MID, 165), width=2)
    ct_zh = render_gold_text("63 张特色卡牌", 28, tracking=1.6, stroke=2.2)
    ct_sub = render_crisp_text("含 28 张瓦库指令牌 ◆ 12 变体残卷 ◆ 9 款餐车料理", 16, font_path=FONT_ZH_MED, fill=ICE_BLUE, stroke=1.3)
    card_box.alpha_composite(ct_zh, (26, 16))
    card_box.alpha_composite(ct_sub, (26 + ct_zh.width + 14, 25))
    canvas.alpha_composite(card_box, (cx_p, cy_p))

    card_specs = [
        dict(port=MOD / "images/packed/card_portraits/silent/things_destroy_evidence.png",
             zh="销毁证据", desc="本回合，你丢弃的下一张\n非[gold]奇巧[/gold]牌将[gold]消耗[/gold]。", ctype="技能", fkind="skill",
             fmat="card_frame_green_mat", bmat="card_banner_uncommon_mat", ekind="silent", cost="1", ench=None),
        dict(port=MOD / "images/packed/card_portraits/ironclad/things_collision.png",
             zh="对撞", desc="造成[blue]10[/blue]点伤害。\n敌人失去[blue]2[/blue]点[gold]力量[/gold]。", ctype="攻击", fkind="attack",
             fmat="card_frame_red_mat", bmat="card_banner_uncommon_mat", ekind="ironclad", cost="1", ench="things_split.png"),
        dict(port=MOD / "images/packed/card_portraits/event/things_daylight.png",
             zh="白昼", desc="造成[blue]12[/blue]点伤害。\n若上一张为技能牌，\n获[gold]1[/gold]能量并抽[blue]1[/blue]张牌。", ctype="攻击", fkind="ancient",
             fmat="card_frame_colorless_mat", bmat="card_banner_ancient_mat", ekind="colorless", cost="1", ench="things_sunscorched.png"),
        dict(port=MOD / "images/packed/card_portraits/event/things_nightfall.png",
             zh="长夜", desc="获得[blue]10[/blue]点[gold]格挡[/gold]。\n若上一张为攻击牌，\n抽[blue]1[/blue]牌并获[blue]1[/blue]层[gold]残影[/gold]。", ctype="技能", fkind="skill",
             fmat="card_frame_colorless_mat", bmat="card_banner_rare_mat", ekind="colorless", cost="1", ench="things_permafrost.png"),
        dict(port=MOD / "images/packed/card_portraits/silent/things_soulfysh_disease.png",
             zh="异鱼症", desc="获得[blue]1[/blue]层[gold]无实体[/gold]。\n将1张[gold]呼唤[/gold]加入\n你的[gold]手牌[/gold]。", ctype="技能", fkind="skill",
             fmat="card_frame_green_mat", bmat="card_banner_rare_mat", ekind="silent", cost="2", ench="things_disperse.png"),
    ]
    bgr = cv2.cvtColor(np.asarray(canvas.convert("RGB")), cv2.COLOR_RGB2BGR)
    mid = (len(card_specs) - 1) * 0.5
    for idx in [0, 4, 1, 3, 2]:
        sp = card_specs[idx]
        c_im = render_sts2_card(
            sp["port"], sp["zh"], sp["desc"],
            card_type_zh=sp["ctype"], frame_kind=sp["fkind"],
            frame_mat=sp["fmat"], banner_mat=sp["bmat"],
            energy_kind=sp["ekind"], cost_text=sp["cost"],
            enchantment_icon=(MOD / "images/enchantments" / sp["ench"]) if sp["ench"] else None,
        )
        rel = idx - mid
        fx = (cx_p + cw_p * 0.5) + rel * 172.0
        fy = (cy_p + 244.0) + (rel * rel) * 7.5 - (10.0 if abs(rel) < 0.2 else 0.0)
        sc = 0.345 if abs(rel) < 0.2 else (0.325 if abs(rel) <= 1.2 else 0.305)
        composite_bgra(bgr, pil_to_bgra(c_im), (fx, fy), scale=sc, alpha=1.0, angle_deg=-rel * 4.2)
    canvas = Image.fromarray(cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)).convert("RGBA")

    # --- BOTTOM-LEFT: All 9 Original Enchantments (5 top + 4 bottom centered!) ---
    ex, ey, ew, eh = 52, 616, 840, 344
    ench_box = make_hover_tip_panel(ew, eh, alpha=0.95)
    ImageDraw.Draw(ench_box).rounded_rectangle((3, 3, ew - 4, eh - 4), radius=7, outline=(*GOLD_MID, 165), width=2)
    et_zh = render_gold_text("9 种原创附魔", 28, tracking=1.6, stroke=2.2)
    et_sub = render_crisp_text("BLITZ SHOP & EVENTS ◆ +4 NEW", 16, font_path=FONT_EN_BOLD, fill=ICE_BLUE, stroke=1.3, tracking=1.3)
    ench_box.alpha_composite(et_zh, (26, 16))
    ench_box.alpha_composite(et_sub, (26 + et_zh.width + 16, 25))

    ench_items = [
        ("things_split.png", "分裂", "耗能与数值减半"),
        ("things_overclocked.png", "过载", "-1费 · 打出失血"),
        ("things_disperse.png", "消散", "赋予「虚无」"),
        ("things_weighted.png", "配重", "+1费 · 伤挡翻倍"),
        ("things_counterfeit_approval.png", "伪劣认证", "首打固有保留"),
        ("things_bottom_decked.png", "沉铅", "首洗置于牌底"),
        ("things_second_turn.png", "暗藏", "指定回合置顶"),
        ("things_permafrost.png", "永冻", "入手「冻结」"),
        ("things_sunscorched.png", "日炙", "减费 · 入手着火"),
    ]
    for i, (ef, ezh, etag) in enumerate(ench_items):
        if i < 5:
            row_n, ci, ry = 5, i, 74
        else:
            row_n, ci, ry = 4, i - 5, 206
        slot_w = 158
        row_ox = (ew - row_n * slot_w) // 2
        cx_i = row_ox + ci * slot_w + slot_w // 2
        glow_c = (255, 186, 98) if i >= 5 else (202, 152, 245)
        ench_box.alpha_composite(make_soft_glow(74, 74, glow_c, alpha=60), (cx_i - 37, ry - 4))
        ic = load_rgba(MOD / "images/enchantments" / ef).resize((62, 62), Image.Resampling.LANCZOS)
        ench_box.alpha_composite(ic, (cx_i - 31, ry + 2))
        s1 = render_gold_text(ezh, 21, tracking=0.8, stroke=1.8)
        s2 = render_crisp_text(etag, 15, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.2, max_width=slot_w - 8)
        ench_box.alpha_composite(s1, (cx_i - s1.width // 2, ry + 69))
        ench_box.alpha_composite(s2, (cx_i - s2.width // 2, ry + 98))
    canvas.alpha_composite(ench_box, (ex, ey))

    # --- BOTTOM-RIGHT: 38 Custom Relics (2x6 Featured Sockets in Ornate Gold Frames) ---
    rx, ry, rw_p, rh_p = 914, 616, 954, 344
    rel_box = make_hover_tip_panel(rw_p, rh_p, alpha=0.95)
    ImageDraw.Draw(rel_box).rounded_rectangle((3, 3, rw_p - 4, rh_p - 4), radius=7, outline=(*GOLD_MID, 165), width=2)
    rt_zh = render_gold_text("38 件原创遗物", 28, tracking=1.6, stroke=2.2)
    rt_sub = render_crisp_text("38 CUSTOM RELICS ◆ +23 NEW IN v3.0.0", 16, font_path=FONT_EN_BOLD, fill=ICE_BLUE, stroke=1.3, tracking=1.3)
    rel_box.alpha_composite(rt_zh, (26, 16))
    rel_box.alpha_composite(rt_sub, (26 + rt_zh.width + 16, 25))

    relic_items = [
        ("things_gilded_pass.png", "金边通票"),
        ("things_star_rail_timetable.png", "星轨时刻表"),
        ("things_clockwork_finch_overclocked.png", "超频机械雀"),
        ("things_full_moon_dial.png", "满月石盘"),
        ("things_star_blade.png", "星坯剑"),
        ("things_star_mirror.png", "星坯镜"),
        ("things_solar_mark.png", "烈日印记"),
        ("things_lunar_mark.png", "冷月印记"),
        ("things_silver_cloche.png", "银盖餐盒"),
        ("things_lingering_stopper.png", "余香瓶塞"),
        ("things_return_receipt.png", "退货收据"),
        ("things_bottled_echo.png", "瓶中回声"),
    ]
    r_frame = RELIC_FRAME_RAW.resize((90, 90), Image.Resampling.LANCZOS)
    r_glow = make_soft_glow(96, 96, GOLD_MID, alpha=58)
    for idx, (rf, rzh) in enumerate(relic_items):
        col, row = idx % 6, idx // 6
        slot_w = 148
        ox_r = (rw_p - 6 * slot_w) // 2
        cx_r = ox_r + col * slot_w + slot_w // 2
        sy_r = 72 + row * 132
        rel_box.alpha_composite(r_glow, (cx_r - 48, sy_r - 3))
        rp = MOD / "images/relics" / rf
        ric = load_rgba(rp).resize((66, 66), Image.Resampling.LANCZOS)
        rel_box.alpha_composite(ric, (cx_r - 33, sy_r + 12))
        rel_box.alpha_composite(r_frame, (cx_r - 45, sy_r))
        rlbl = render_crisp_text(rzh, 17, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.4, max_width=slot_w - 8)
        rel_box.alpha_composite(rlbl, (cx_r - rlbl.width // 2, sy_r + 95))
    canvas.alpha_composite(rel_box, (rx, ry))

    draw_bottom_ribbon(canvas, "新增 38 瓶药水（含 12 款星海特调）◆ 52 张新牌 · 23 件新遗物 · 4 种新附魔接入急速商店")
    return canvas


# ---------------------------------------------------------------------------
# Slide 09: Act II "The Depths" Full Ecosystem (Now ALL 4 Exclusive Elites!)
# ---------------------------------------------------------------------------
def build_slide_09() -> Image.Image:
    canvas = build_dark_backdrop(MOD / "images/rooms/cave_quartz/cave_quartz_00.png", (10, 18, 28), brighten=0.28, blur=8.0)
    canvas = add_ambient_particles(canvas, seed=109, rgb=(135, 222, 248), count=38)
    draw_poster_header(
        canvas,
        "第二幕「深处」完整生态",
        "ALTERNATE ACT II: THE DEPTHS ◆ 14 ENEMIES & 4 EXCLUSIVE ELITES",
    )

    # Left: Depths Stone Slab Map with Inkmaw stamp & updated 50/75/100g co-op crossroads!
    map_ren = DepthsMapIntroRenderer()
    map_bgr = map_ren.render_boss_map_intro("abyssal_inkmaw", "", "", local_t=0.82, dur=1.0, act_key="things_depths")
    map_pil = Image.fromarray(cv2.cvtColor(map_bgr, cv2.COLOR_BGR2RGB)).convert("RGBA")
    map_crop = cover_crop(map_pil, 514, 784, cx_frac=0.50, cy_frac=0.45, zoom=1.08)
    draw_framed_panel(
        canvas, map_crop, 52, 172, 514, 784,
        title_zh="深处石板地图 · 付费横路",
        subtitle="50 / 75 / 100G CO-OP CROSSROADS",
        title_size=30, sub_size=17, with_reticle=True,
    )

    # Right Top: 2 Signature Regular Encounters (Chromatic Slime + Scale-Peeler Wyrm)
    slime = grab_frame_sec(PROMO / "renders/creatures/chromatic_slime.mp4", 1.32)
    peeler = grab_frame_sec(PROMO / "renders/creatures/scale_peeler.mp4", 1.80)
    tw, th = 626, 398
    for i, (im, cxf, cyf, zm, zh, en) in enumerate([
        (slime, 0.56, 0.55, 1.14, "异彩史莱姆", "CHROMATIC SLIME ◆ 7-FORM FISSION"),
        (peeler, 0.52, 0.54, 1.14, "刮甲石蚓", "SCALE-PEELER WYRM ◆ ARMOR PEEL"),
    ]):
        draw_framed_panel(
            canvas, cover_crop(im, tw, th, cx_frac=cxf, cy_frac=cyf, zoom=zm),
            592 + i * (tw + 24), 172, tw, th,
            title_zh=zh, subtitle=en, border_rgb=GOLD_MID,
            title_size=30, sub_size=17,
        )

    # Right Bottom: ALL 4 Exclusive Depths Elites (incl. Human-Face Column 人面柱!)
    twins_mid = grab_frame_sec(V6_MP4, 48.2).crop((780, 362, 1790, 885))
    tw_w, tw_h = twins_mid.size
    pad_top, pad_bot = 210, 140
    twins_raw = Image.new("RGBA", (tw_w, tw_h + pad_top + pad_bot), (18, 28, 22, 255))
    twins_raw.paste(twins_mid.crop((0, 0, tw_w, 26)).resize((tw_w, pad_top + 10), Image.Resampling.BILINEAR), (0, 0))
    twins_raw.paste(twins_mid.crop((0, tw_h - 32, tw_w, tw_h)).resize((tw_w, pad_bot + 10), Image.Resampling.BILINEAR), (0, pad_top + tw_h - 10))
    twins_raw.paste(twins_mid, (0, pad_top))

    sal_raw = grab_frame_sec(PROMO / "renders/creatures/salamander_v2.mp4", 2.01)
    jel_raw = grab_frame_sec(PROMO / "renders/creatures/jellyfish_v2.mp4", 1.65)
    col_raw = grab_frame_idx(PROMO / "renders/creatures/column_v2.mp4", 75)

    elites = [
        (twins_raw, 0.50, 0.50, 1.00, "菌根双生子", "MYCORRHIZAL TWINS"),
        (sal_raw, 0.63, 0.56, 1.24, "逆流蝾螈", "REVERSE SALAMANDER"),
        (jel_raw, 0.63, 0.52, 1.24, "收音水母", "RADIO JELLYFISH"),
        (col_raw, 0.67, 0.50, 1.22, "人面柱", "HUMAN-FACE COLUMN"),
    ]
    ew, eh, eg = 304, 360, 20
    el_pill = make_tag_pill("深处精英", bg=(18, 34, 46, 225), border=ICE_BLUE, text_rgb=(210, 240, 255), text_size=14, pad_x=9, h=25)
    for j, (im, cxf, cyf, zm, zh, en) in enumerate(elites):
        draw_framed_panel(
            canvas, cover_crop(im, ew, eh, cx_frac=cxf, cy_frac=cyf, zoom=zm),
            592 + j * (ew + eg), 596, ew, eh,
            title_zh=zh, subtitle=en, border_rgb=(146, 198, 224),
            top_left_badge=el_pill,
            title_size=25, sub_size=15,
        )

    draw_bottom_ribbon(canvas, "6 组弱敌 / 10 组强敌 / 4 组专属精英 / 双专属首领（渊墨巨蛸 · 人面塔）◆ 与巢穴并列第二幕")
    return canvas


# ---------------------------------------------------------------------------
# Slide 10: 381-Key Native Mod Settings, Low-Perf / Mobile & Co-op Sync
# ---------------------------------------------------------------------------
def _draw_ui_showcase_card(
    canvas: Image.Image,
    art: Image.Image,
    x: int,
    y: int,
    w: int,
    h: int,
    *,
    header_zh: str,
    header_sub: str,
    border_rgb: tuple[int, int, int],
    tag_text: str,
    tag_bg: tuple[int, int, int, int],
    bg_rgba: tuple[int, int, int, int] = (11, 22, 30, 255),
    with_reticle: bool = False,
) -> None:
    """Dedicated top header cap + full un-clipped UI screenshot underneath (zero text overlap!)."""
    cap_h = 68
    pad = 22
    sh = Image.new("RGBA", (w + pad * 2, h + pad * 2), (0, 0, 0, 0))
    ImageDraw.Draw(sh).rounded_rectangle((pad, pad + 6, pad + w, pad + h + 6), radius=6, fill=(0, 0, 0, 185))
    sh = sh.filter(ImageFilter.GaussianBlur(radius=11))
    canvas.alpha_composite(sh, (x - pad, y - pad))

    panel = Image.new("RGBA", (w, h), bg_rgba)
    # Top obsidian-slate header bar
    cap = make_hover_tip_panel(w, cap_h, alpha=0.98)
    t_s = render_gold_text(header_zh, 24, tracking=1.2, stroke=2.0, max_width=w - 170)
    s_s = render_crisp_text(header_sub, 14, font_path=FONT_ZH_MED, fill=ICE_BLUE, stroke=1.0, max_width=w - 170)
    cap.alpha_composite(t_s, (18, 10))
    cap.alpha_composite(s_s, (19, 41))
    tp = make_tag_pill(tag_text, bg=tag_bg, border=border_rgb, text_rgb=GOLD_LIGHT, text_size=14, pad_x=10, h=26)
    cap.alpha_composite(tp, (w - tp.width - 14, (cap_h - tp.height) // 2))
    panel.alpha_composite(cap, (0, 0))

    # Full un-clipped aspect-preserving UI screenshot in bottom area
    img_h = h - cap_h
    fitted = contain_crop(art, w - 8, img_h - 6, bg_rgba=bg_rgba)
    panel.alpha_composite(fitted, (4, cap_h + 2))

    # Crisp brass separator + outer double-bevel frame
    d = ImageDraw.Draw(panel)
    d.line([(4, cap_h), (w - 5, cap_h)], fill=(*border_rgb, 210), width=2)
    d.rectangle((0, 0, w - 1, h - 1), outline=(10, 14, 18, 255), width=4)
    d.rectangle((3, 3, w - 4, h - 4), outline=(*border_rgb, 242), width=2)
    canvas.alpha_composite(panel, (x, y))

    if with_reticle:
        bgr = cv2.cvtColor(np.asarray(canvas.convert("RGB")), cv2.COLOR_RGB2BGR)
        composite_combat_reticle(bgr, x + w * 0.5, y + h * 0.5, w - 14.0, h - 14.0, alpha=0.88, corner_size=24)
        canvas.paste(Image.fromarray(cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)).convert("RGBA"), (0, 0))


def build_slide_10() -> Image.Image:
    tab0 = grab_frame_idx(CLIP_SET, 90)
    popup = grab_frame_idx(CLIP_SET, 225)
    tab3 = grab_frame_idx(CLIP_SET, 340)
    ui_bg = tuple(int(c) for c in tab0.getpixel((40, 40))[:3]) + (255,)

    canvas = build_dark_backdrop(grab_frame_idx(CLIP_REST_STATION, 180), (10, 18, 26), brighten=0.18, blur=12.0)
    canvas = add_ambient_particles(canvas, seed=110, rgb=ICE_BLUE, count=34)
    draw_poster_header(
        canvas,
        "原生可视化配置 · 全平台适配",
        "381 CONFIG KEYS ◆ LOW-PERF, MOBILE TOUCH & MULTIPLAYER SYNC",
        version_pill="v3.0.0 QoL",
    )

    # Panel A (Left, w=652): Full un-clipped Tab 0 showing ALL row labels + right checkmarks + exact highlight box!
    t0_ann = tab0.copy()
    td = ImageDraw.Draw(t0_ann)
    # Verified from grid_f90.jpg: 手机模式 (y=732..) & 低性能模式 (..y=942), row x=[394..1524]
    td.rounded_rectangle((386, 728, 1528, 948), radius=12, outline=(255, 222, 118, 250), width=5)
    t0_crop = t0_ann.crop((374, 10, 1612, 1038))  # 1238x1028 -> ar=1.204, fits 644x544 (1.184) nearly 1:1!
    _draw_ui_showcase_card(
        canvas, t0_crop, 52, 172, 652, 618,
        header_zh="常规 · 手机 / 低性能模式",
        header_sub="专项画质节能与移动端触屏大按钮适配",
        border_rgb=GOLD_LIGHT,
        tag_text="本地独立偏好",
        tag_bg=(24, 52, 64, 240),
        bg_rgba=ui_bg,
    )

    # Panel B (Center, w=504): Full un-clipped NThingsTuningPopup for 想象之兽 (320% / 140% / Forced Boss!)
    # Verified gold border bbox f=225: x=[670..1249], y=[226..853] -> crop with subtle Boss-grid margin
    pop_crop = popup.crop((634, 188, 1286, 892))  # 652x704 -> ar=0.926, fits 496x544 (0.912) nearly 1:1!
    _draw_ui_showcase_card(
        canvas, pop_crop, 728, 172, 504, 618,
        header_zh="单怪数值与权重精调",
        header_sub="数值 50%–300% ◆ 权重 0%–1000% ◆ 必定遭遇",
        border_rgb=GOLD_MID,
        tag_text="调参弹窗",
        tag_bg=(98, 36, 30, 240),
        bg_rgba=(9, 16, 22, 255),
        with_reticle=True,
    )

    # Panel C (Right, w=612): Full un-clipped Tab 3 showing event names + LIVE right-side 3.1% / 3.2% probabilities!
    t3_crop = tab3.crop((374, 10, 1612, 1038))
    _draw_ui_showcase_card(
        canvas, t3_crop, 1256, 172, 612, 618,
        header_zh="全项开关与实时概率",
        header_sub="首领 / 遭遇 / 药水 / 遗物 / 81 奇遇独立管理",
        border_rgb=(140, 202, 236),
        tag_text="实时概率",
        tag_bg=(22, 44, 60, 240),
        bg_rgba=ui_bg,
    )

    # Bottom 3 Sleek Pillar Cards
    pillars = [
        ((118, 214, 246), "379 项联机主机同步", "CO-OP HOST SYNC", "进房自动同步房主数值、权重与开关\n手机与低性能 2 项仅存本地互不干扰"),
        ((238, 108, 102), "恐惧 & 急速模式全适配", "DREAD & BLITZ READY", "10 位首领专属 Dominion 章节支配\n急速商店接入附魔与「琐事遗物」货架"),
        ((244, 198, 94), "双版本统一包 · 零前置", "v0.111.1 + v0.114.0", "自动识别正式版与 public-beta 测试版\n订阅即玩 · 暂停栏 F2 一键问题反馈"),
    ]
    pw_c, ph_c, pg_c = 588, 146, 26
    py_c = 812
    for i, (accent, pzh, pen, pbody) in enumerate(pillars):
        px_c = 52 + i * (pw_c + pg_c)
        card = make_hover_tip_panel(pw_c, ph_c, alpha=0.96)
        cd = ImageDraw.Draw(card)
        cd.rectangle((6, 16, 13, ph_c - 16), fill=(*accent, 240))
        cd.rounded_rectangle((3, 3, pw_c - 4, ph_c - 4), radius=6, outline=(*accent, 118), width=1)
        s_zh = render_gold_text(pzh, 26, tracking=1.4, stroke=2.1)
        s_en = render_crisp_text(pen, 15, font_path=FONT_EN_BOLD, fill=accent, stroke=1.2, tracking=1.3)
        card.alpha_composite(s_zh, (28, 18))
        card.alpha_composite(s_en, (28 + s_zh.width + 14, 26))
        for li, ln in enumerate(pbody.split("\n")):
            card.alpha_composite(render_crisp_text(ln, 19, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.3), (28, 66 + li * 30))
        canvas.alpha_composite(card, (px_c, py_c))

    draw_bottom_ribbon(canvas, "无需任何前置依赖 ◆ 游戏原生设置页直达「琐事 · 模组配置」◆ 一键恢复默认配置")
    return canvas


# ---------------------------------------------------------------------------
# Saving Engine (Master Lossless + <940KB Steam PNG + <940KB Full-HD JPEG)
# ---------------------------------------------------------------------------
def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def save_triple_spec(
    im_rgba: Image.Image,
    master_path: Path,
    steam_png_path: Path,
    steam_jpg_path: Path,
    png_candidates: list[tuple[int, int]],
) -> dict:
    rgb = im_rgba.convert("RGB")
    rgb.save(master_path, format="PNG", optimize=True)

    # Steam 24-bit PNG strictly < MAX_STEAM_BYTES
    chosen_sz = png_candidates[-1]
    chosen_b = 0
    for cw, ch in png_candidates:
        rs = rgb.resize((cw, ch), Image.Resampling.LANCZOS) if rgb.size != (cw, ch) else rgb
        rs.save(steam_png_path, format="PNG", optimize=True, compress_level=9)
        sz = steam_png_path.stat().st_size
        chosen_sz, chosen_b = (cw, ch), sz
        if sz <= MAX_STEAM_BYTES:
            break
    while chosen_b > MAX_STEAM_BYTES and chosen_sz[0] > 480:
        cw = int(round(chosen_sz[0] * 0.92 / 8)) * 8
        ch = int(round(cw * rgb.height / rgb.width / 2)) * 2
        rgb.resize((cw, ch), Image.Resampling.LANCZOS).save(steam_png_path, format="PNG", optimize=True, compress_level=9)
        chosen_sz = (cw, ch)
        chosen_b = steam_png_path.stat().st_size
    assert chosen_b < 1024 * 1024, f"{steam_png_path} exceeded 1 MiB: {chosen_b}"

    # Native full-resolution progressive JPEG strictly < MAX_STEAM_BYTES (for crisp 1080p Steam Web upload!)
    chosen_q = 94
    jpg_b = 0
    for q in (95, 93, 91, 89, 87, 85, 82, 78):
        sub = 0 if q >= 93 else 2
        rgb.save(steam_jpg_path, format="JPEG", quality=q, optimize=True, progressive=True, subsampling=sub)
        jb = steam_jpg_path.stat().st_size
        chosen_q, jpg_b = q, jb
        if jb <= MAX_STEAM_BYTES:
            break
    assert jpg_b < 1024 * 1024, f"{steam_jpg_path} exceeded 1 MiB: {jpg_b}"

    print(
        f"SAVED {steam_png_path.name:34s} | "
        f"PNG {chosen_sz[0]:4d}x{chosen_sz[1]:<4d} {chosen_b/1024:6.1f} KB | "
        f"JPG {rgb.width:4d}x{rgb.height:<4d} q={chosen_q} {jpg_b/1024:6.1f} KB | "
        f"MASTER {master_path.stat().st_size/1024:7.1f} KB"
    )
    return {
        "name": steam_png_path.name,
        "master": {"file": str(master_path.relative_to(OUT_ROOT)), "w": rgb.width, "h": rgb.height, "bytes": master_path.stat().st_size, "kb": round(master_path.stat().st_size / 1024.0, 1), "sha256": sha256_file(master_path)},
        "steam_png": {"file": str(steam_png_path.relative_to(OUT_ROOT)), "w": chosen_sz[0], "h": chosen_sz[1], "bytes": chosen_b, "kb": round(chosen_b / 1024.0, 1), "sha256": sha256_file(steam_png_path)},
        "steam_jpg_1080p": {"file": str(steam_jpg_path.relative_to(OUT_ROOT)), "w": rgb.width, "h": rgb.height, "quality": chosen_q, "bytes": jpg_b, "kb": round(jpg_b / 1024.0, 1), "sha256": sha256_file(steam_jpg_path)},
    }


# ---------------------------------------------------------------------------
# QA Boards: Multi-Scale Steam Grid Icon Audit, Contact Sheet, Before/After
# ---------------------------------------------------------------------------
def build_review_boards(cov_cyan: Image.Image, cov_gold: Image.Image, slides: list[tuple[str, Image.Image]], stats: list[dict]) -> None:
    steam_bg = (27, 40, 56, 255)  # Authentic Steam Workshop dark slate #1b2838
    old_cov_p = OLD_WORKSHOP / "image.png"
    old_cov = load_rgba(old_cov_p) if old_cov_p.is_file() else Image.new("RGBA", (768, 768), (20, 24, 30, 255))

    # 1. Multi-Scale Steam Grid Icon Audit (Old v2 vs New v3 Cyan II vs New v3 Gold II)
    aw, ah = 1920, 1040
    aud = Image.new("RGBA", (aw, ah), steam_bg)
    hdr = render_gold_text("主图标多尺度 Steam 创意工坊实景审阅", 38, tracking=2.6, stroke=2.4)
    sub = render_crisp_text("512PX DETAIL ◆ 268PX STEAM BROWSE GRID ◆ 128PX LIST ◆ 64PX MINI", 18, font_path=FONT_EN_BOLD, fill=ICE_BLUE, stroke=1.4)
    aud.alpha_composite(hdr, (aw // 2 - hdr.width // 2, 26))
    aud.alpha_composite(sub, (aw // 2 - sub.width // 2, 80))

    cols = [
        ("旧版 v2.0.0（现网基线）", old_cov, (160, 168, 178)),
        ("新版 v3.0.0 · 原版青蓝 II（主推）", cov_cyan, GOLD_LIGHT),
        ("新版 v3.0.0 · 宣传片纯金 II（备选）", cov_gold, GOLD_MID),
    ]
    for ci, (lbl, im, lcol) in enumerate(cols):
        cx = 76 + ci * 604 + 280
        ls = render_crisp_text(lbl, 24, font_path=FONT_ZH_BOLD, fill=lcol, stroke=1.6)
        aud.alpha_composite(ls, (cx - ls.width // 2, 126))
        # 460px main hero preview
        big = im.resize((460, 460), Image.Resampling.LANCZOS)
        aud.alpha_composite(big, (cx - 230, 168))
        # 268px Steam Browse card simulation
        card_w = 290
        card_x = cx - 230
        card_y = 660
        d = ImageDraw.Draw(aud)
        d.rectangle((card_x - 6, card_y - 6, card_x + 274, card_y + 324), fill=(20, 30, 42, 255), outline=(52, 72, 94, 255), width=1)
        aud.alpha_composite(im.resize((268, 268), Image.Resampling.LANCZOS), (card_x, card_y))
        aud.alpha_composite(render_crisp_text("尖塔：琐事-STS2_Things", 16, fill=(224, 232, 240), stroke=0.8), (card_x + 4, card_y + 276))
        aud.alpha_composite(render_crisp_text("268×268 Steam 网格卡", 14, fill=(132, 162, 188), stroke=0.6), (card_x + 4, card_y + 298))
        # 128px & 64px mini sizes stacked to the right
        mx = card_x + 298
        aud.alpha_composite(im.resize((128, 128), Image.Resampling.LANCZOS), (mx, card_y))
        aud.alpha_composite(render_crisp_text("128×128", 14, font_path=FONT_EN_BOLD, fill=(168, 190, 210), stroke=0.8), (mx, card_y + 134))
        aud.alpha_composite(im.resize((64, 64), Image.Resampling.LANCZOS), (mx, card_y + 178))
        aud.alpha_composite(render_crisp_text("64×64", 14, font_path=FONT_EN_BOLD, fill=(168, 190, 210), stroke=0.8), (mx, card_y + 248))
    aud.convert("RGB").save(OUT_REVIEW / "v3_icon_multiscale_audit.png", optimize=True)

    # 2. Full v3.0.0 10-Slide + Dual-Icon Contact Sheet (2560px crisp overview -> saved at 1920x1280)
    cw_s, ch_s = 1920, 1240
    cs = Image.new("RGBA", (cw_s, ch_s), (14, 18, 26, 255))
    cs_h = render_gold_text("尖塔：琐事 v3.0.0 — 创意工坊主图标 & 10 张旗舰展示图总览", 36, tracking=2.4, stroke=2.4)
    cs.alpha_composite(cs_h, (cw_s // 2 - cs_h.width // 2, 22))
    # Top row: 2 main icons + spec summary panel
    cs.alpha_composite(cov_cyan.resize((250, 250), Image.Resampling.LANCZOS), (44, 88))
    cs.alpha_composite(render_crisp_text("image.png（青蓝 II）", 16, fill=GOLD_LIGHT, stroke=1.0), (88, 344))
    cs.alpha_composite(cov_gold.resize((250, 250), Image.Resampling.LANCZOS), (314, 88))
    cs.alpha_composite(render_crisp_text("image_gold.png（纯金 II）", 16, fill=GOLD_MID, stroke=1.0), (344, 344))
    info = make_hover_tip_panel(1284, 250, alpha=0.95)
    info.alpha_composite(render_gold_text("v3.0.0「征程」三规格全量导出清单", 28, stroke=2.0), (28, 22))
    bullets = [
        "• 无损母版 (masters_hd/)：1024×1024 主图标 ×2 + 1920×1080 展示图 ×10",
        "• Steam PNG (steam_png/)：严格 < 940 KB 24-bit RGB（兼容 ModUploader.exe / ISteamUGC 1 MiB 硬上限）",
        "• 高清 JPG (steam_jpg_1080p/)：全分辨率 1024×1024 / 1920×1080 渐进式 JPEG（< 940 KB，适配网页端高清上传）",
        "• 全套采用 2× 超采样鎏金宋体与防断笔英文字体，修复 v2 小字缺笔、移除已删卡牌「追忆」、补齐深处第 4 精英「人面柱」",
        "• 状态：仅落盘本地 STS2_Things/build/workshop/v3.0.0/，未修改现网上传目录，未执行推送",
    ]
    for bi, bt in enumerate(bullets):
        info.alpha_composite(render_crisp_text(bt, 18, font_path=FONT_ZH_MED, fill=IVORY_TEXT, stroke=1.1), (28, 68 + bi * 32))
    cs.alpha_composite(info, (592, 88))

    # 2x5 grid of all 10 slides
    tw, th, gx, gy = 354, 199, 16, 46
    ox, oy = 44, 392
    stat_map = {s["name"]: s for s in stats}
    for i, (fname, sim) in enumerate(slides):
        c, r = i % 5, i // 5
        x0, y0 = ox + c * (tw + gx), oy + r * (th + gy)
        thumb = sim.resize((tw, th), Image.Resampling.LANCZOS)
        ImageDraw.Draw(thumb).rectangle((0, 0, tw - 1, th - 1), outline=(*BRASS_LINE, 210), width=2)
        cs.alpha_composite(thumb, (x0, y0))
        st = stat_map.get(fname, {})
        pk = st.get("steam_png", {}).get("kb", 0)
        jk = st.get("steam_jpg_1080p", {}).get("kb", 0)
        lbl = f"{fname.replace('.png', '')}  ({pk:.0f}K PNG / {jk:.0f}K JPG)"
        cs.alpha_composite(render_crisp_text(lbl, 13, font_path=FONT_EN_BOLD, fill=(216, 222, 232), stroke=0.9, max_width=tw), (x0 + 2, y0 + th + 6))
    # Plus extra vertical padding crop
    cs = cs.crop((0, 0, cw_s, oy + 2 * (th + gy) + 20))
    cs.convert("RGB").save(OUT_REVIEW / "v3_workshop_contact_sheet.png", optimize=True)

    # 3. Direct Before (v2.0.0) vs After (v3.0.0) Comparison Board
    bw, bh = 1920, 1140
    ba = Image.new("RGBA", (bw, bh), (14, 17, 24, 255))
    ba_h = render_gold_text("创意工坊视觉升级对比：v2.0.0 现网基线  →  v3.0.0 旗舰精制版", 36, tracking=2.0, stroke=2.4)
    ba.alpha_composite(ba_h, (bw // 2 - ba_h.width // 2, 22))
    # Top band: BEFORE (v2.0.0, 1 icon + 6 slides)
    ba.alpha_composite(make_tag_pill("BEFORE · 旧版 v2.0.0（1 主图标 + 6 展示图）", bg=(52, 56, 66, 240), border=(150, 158, 170), text_rgb=(220, 226, 234), text_size=18, h=34), (44, 86))
    ba.alpha_composite(old_cov.resize((256, 256), Image.Resampling.LANCZOS), (44, 134))
    old_files = sorted((OLD_WORKSHOP / "previews").glob("*.png")) if (OLD_WORKSHOP / "previews").exists() else []
    for i, op in enumerate(old_files[:6]):
        x0 = 330 + i * 258
        oim = load_rgba(op).resize((246, 138), Image.Resampling.LANCZOS)
        ba.alpha_composite(oim, (x0, 192))
        ba.alpha_composite(render_crisp_text(op.stem, 12, font_path=FONT_EN_BOLD, fill=(166, 174, 186), stroke=0.7, max_width=246), (x0, 336))
    # Divider
    draw_brass_divider(ba, bw // 2, 428, 860, diamond_r=7)
    # Bottom band: AFTER (v3.0.0, 2 icons + 10 slides)
    ba.alpha_composite(make_tag_pill("AFTER · 新版 v3.0.0（2 版主图标 + 10 张旗舰展示图 · 1080p 实机渲染）", bg=(112, 34, 34, 242), border=GOLD_LIGHT, text_size=18, h=34), (44, 456))
    ba.alpha_composite(cov_cyan.resize((256, 256), Image.Resampling.LANCZOS), (44, 510))
    ba.alpha_composite(cov_gold.resize((256, 256), Image.Resampling.LANCZOS), (44, 790))
    for i, (fname, sim) in enumerate(slides):
        c, r = i % 5, i // 5
        x0 = 330 + c * 310
        y0 = 528 + r * 268
        tim = sim.resize((294, 165), Image.Resampling.LANCZOS)
        ImageDraw.Draw(tim).rectangle((0, 0, 293, 164), outline=(*GOLD_MID, 220), width=2)
        ba.alpha_composite(tim, (x0, y0))
        ba.alpha_composite(render_crisp_text(fname.replace(".png", ""), 12, font_path=FONT_EN_BOLD, fill=GOLD_LIGHT, stroke=0.7), (x0, y0 + 172))
    ba.convert("RGB").save(OUT_REVIEW / "v3_before_after_comparison.png", optimize=True)
    print(f"SAVED review boards under {OUT_REVIEW}")


# ---------------------------------------------------------------------------
# Entrypoint
# ---------------------------------------------------------------------------
SLIDE_REGISTRY = [
    ("01", "01-act3-journey-overview.png", build_slide_01),
    ("02", "02-boss-imagination-beast.png", build_slide_02),
    ("03", "03-boss-sun-and-moon.png", build_slide_03),
    ("04", "04-all-ten-bosses-bgm.png", build_slide_04),
    ("05", "05-new-elites-encounters.png", build_slide_05),
    ("06", "06-five-minigame-events.png", build_slide_06),
    ("07", "07-81-events-gallery.png", build_slide_07),
    ("08", "08-potions-cards-relics.png", build_slide_08),
    ("09", "09-act2-depths-ecosystem.png", build_slide_09),
    ("10", "10-settings-mobile-compat.png", build_slide_10),
]


def main() -> None:
    parser = argparse.ArgumentParser(description="Build STS2_Things v3.0.0 Workshop media suite.")
    parser.add_argument("--only", type=str, default="", help="Comma-separated keys: cover,01,02,...,10,review")
    args = parser.parse_args()
    wanted = {k.strip() for k in args.only.split(",") if k.strip()} if args.only else None

    cover_sizes = [(960, 960), (896, 896), (832, 832), (768, 768), (720, 720), (672, 672), (640, 640)]
    preview_sizes = [(1440, 810), (1360, 765), (1280, 720), (1200, 675), (1152, 648), (1120, 630), (1056, 594)]

    manifest_path = OUT_ROOT / "manifest_v3.json"
    prev_map: dict[str, dict] = {}
    if manifest_path.is_file():
        for entry in json.loads(manifest_path.read_text(encoding="utf-8")):
            prev_map[entry["name"]] = entry

    if wanted is None or "cover" in wanted:
        cov_cyan = build_cover(gold_ii=False)
        cov_gold = build_cover(gold_ii=True)
        prev_map["image.png"] = save_triple_spec(
            cov_cyan, OUT_MASTERS / "image_1024.png", OUT_STEAM_PNG / "image.png", OUT_STEAM_JPG / "image_1024.jpg", cover_sizes,
        )
        prev_map["image_gold.png"] = save_triple_spec(
            cov_gold, OUT_MASTERS / "image_gold_1024.png", OUT_STEAM_PNG / "image_gold.png", OUT_STEAM_JPG / "image_gold_1024.jpg", cover_sizes,
        )
    else:
        cov_cyan = load_rgba(OUT_MASTERS / "image_1024.png")
        cov_gold = load_rgba(OUT_MASTERS / "image_gold_1024.png")

    slides_im: list[tuple[str, Image.Image]] = []
    for key, fname, fn in SLIDE_REGISTRY:
        if wanted is None or key in wanted:
            im = fn()
            jpg_name = fname.replace(".png", ".jpg")
            prev_map[fname] = save_triple_spec(
                im, OUT_MASTERS / fname, OUT_STEAM_PNG_PREV / fname, OUT_STEAM_JPG_PREV / jpg_name, preview_sizes,
            )
            slides_im.append((fname, im))
        elif (OUT_MASTERS / fname).is_file():
            slides_im.append((fname, load_rgba(OUT_MASTERS / fname)))

    order = ["image.png", "image_gold.png"] + [fn for _, fn, _ in SLIDE_REGISTRY]
    ordered_stats = [prev_map[k] for k in order if k in prev_map]
    manifest_path.write_text(json.dumps(ordered_stats, indent=2, ensure_ascii=False), encoding="utf-8")

    if wanted is None or "review" in wanted or len(slides_im) == len(SLIDE_REGISTRY):
        build_review_boards(cov_cyan, cov_gold, slides_im, ordered_stats)
    print(f"DONE: {len(ordered_stats)} items recorded in {manifest_path}")


if __name__ == "__main__":
    main()
