#!/usr/bin/env python3
"""
STS2_Things (尖塔：琐事) v3.0.0 — Epic Release Trailer Compositor (1920x1080 @ 60fps, 120.000s).

Reuses genuine unpacked Slay the Spire 2 vanilla assets from STS2-V111/:
  - Fonts: SourceHanSerifSC-Bold/Medium.otf, kreon_bold/regular.ttf, spectral_bold.ttf
  - UI Frames: images/ui/hover_tip.png (true Godot NinePatchRect), reward_banner.png,
    reward_panel.png, relic_inspect_frame.png, sts2_logo_static.png, shop_rug.png
  - Card Templates: images/atlases/ui_atlas_{0,1}.png (card_frame_{attack,skill,power,quest}_s,
    card_portrait_border_*_s, card_banner, card_portrait_border_plaque_s, energy_{silent,defect,ironclad,colorless,quest})
  - VFX Sprites: images/vfx/globby_spark.png, light.png, bubble_particle.png

Dedicated showcases per user direction:
  - Events (99.33 -> 102.76s): pure rapid full-bleed flashes of 16 live 3440x1616 event illustrations (no text walls).
  - Potions (88.73 -> 95.18s): standalone floor stage — hero bottle drops center with gravity + squash-and-stretch
    bounce + spark burst, followed by a sweeping wave-cascade drop of all 29 unique mod potions settling into a
    multi-column grid, with live exact [gold]/[blue] effects displayed underneath inside the native STS2 hover_tip.png box!

Strict accuracy guardrails:
  - Only uses live runtime images/events/*.png (never unmerged staged Anima LoRA repaints).
  - Never claims custom Act 3 boss BGM is shipped.
  - Phase 3 railway boss strictly named "未竟之作 #A???? 明 / Unfinished #A????: Solunar".
"""

from __future__ import annotations

import argparse
import hashlib
import math
import re
import subprocess
import time
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

Image.MAX_IMAGE_PIXELS = None

W, H = 1920, 1080
FPS = 60
DURATION_SEC = 120.0
N_FRAMES = int(round(DURATION_SEC * FPS))  # 7,200 exact frames

# Authentic Slay the Spire 2 palette (from hover_tip.tscn / MegaRichTextLabel)
COL_VANILLA_GOLD = (239, 200, 81)    # Color(0.937, 0.784, 0.318) exact hover_tip.tscn Title!
COL_VANILLA_BLUE = (134, 214, 248)   # STS2 [blue] numeric highlight
COL_VANILLA_CREAM = (242, 234, 216)  # STS2 body text ivory
COL_GOLD_HI = (252, 231, 170)
COL_GOLD_MID = (232, 189, 102)
COL_GOLD_LO = (174, 123, 44)
COL_IVORY = (245, 236, 218)
COL_SILVER = (188, 199, 218)
COL_CYAN = (107, 212, 232)
COL_AMBER = (242, 134, 72)

VANILLA_ROOT = Path(r"d:\Things\Things-Workspace\STS2-V111")
FONT_STS_ZHS_B = str(VANILLA_ROOT / "fonts/zhs/SourceHanSerifSC-Bold.otf")
FONT_STS_ZHS_M = str(VANILLA_ROOT / "fonts/zhs/SourceHanSerifSC-Medium.otf")
FONT_STS_KREON_B = str(VANILLA_ROOT / "fonts/kreon_bold.ttf")
FONT_STS_KREON_R = str(VANILLA_ROOT / "fonts/kreon_regular.ttf")
FONT_STS_SPECTRAL_B = str(VANILLA_ROOT / "fonts/spectral_bold.ttf")
FONT_WIN_SANS = r"C:\Windows\Fonts\NotoSansSC-VF.ttf"


# ---------------------------------------------------------------------------
# Math & Easing Helpers
# ---------------------------------------------------------------------------
def clamp01(x: float) -> float:
    return 0.0 if x <= 0.0 else (1.0 if x >= 1.0 else x)


def smoothstep(x: float) -> float:
    x = clamp01(x)
    return x * x * (3.0 - 2.0 * x)


def smootherstep(x: float) -> float:
    x = clamp01(x)
    return x * x * x * (x * (x * 6.0 - 15.0) + 10.0)


def ease_out_cubic(x: float) -> float:
    x = clamp01(x)
    return 1.0 - (1.0 - x) ** 3


def ease_out_quart(x: float) -> float:
    x = clamp01(x)
    return 1.0 - (1.0 - x) ** 4


def ease_in_out_cubic(x: float) -> float:
    x = clamp01(x)
    return 4 * x * x * x if x < 0.5 else 1 - ((-2 * x + 2) ** 3) / 2


def num_key(name: str) -> tuple:
    nums = re.findall(r"\d+", name)
    return (int(nums[-1]) if nums else 0, name)


def drop_bounce_physics(dt: float, fall_dur: float = 0.34, drop_h: float = 680.0,
                        b1_dur: float = 0.24, b1_h: float = 78.0,
                        b2_dur: float = 0.14, b2_h: float = 20.0) -> tuple[float, float, float, float]:
    """
    Physical gravity fall + two parabolic bounces with cartoon-crisp squash & stretch.
    Returns (y_offset_above_floor_px [<=0], scale_x, scale_y, impact_flash [0..1]).
    """
    if dt < 0.0:
        return (-drop_h - 400.0, 0.90, 1.12, 0.0)
    if dt < fall_dur:
        u = dt / fall_dur
        y_off = -drop_h * (1.0 - u * u)
        # Subtle vertical stretch as velocity accelerates downward
        stretch = 0.14 * (u ** 1.5)
        return (y_off, 1.0 - stretch * 0.65, 1.0 + stretch, 0.0)
    t1 = dt - fall_dur
    if t1 < 0.065:
        # Contact squash right on touchdown!
        s = math.sin((t1 / 0.065) * math.pi)
        return (0.0, 1.0 + 0.28 * s, 1.0 - 0.26 * s, 1.0 - t1 / 0.065)
    t1b = t1 - 0.065
    if t1b < b1_dur:
        u = t1b / b1_dur
        y_off = -4.0 * b1_h * u * (1.0 - u)
        vel_mag = abs(1.0 - 2.0 * u)
        return (y_off, 1.0 - 0.06 * vel_mag, 1.0 + 0.07 * vel_mag, 0.0)
    t2 = t1b - b1_dur
    if t2 < 0.045:
        s = math.sin((t2 / 0.045) * math.pi)
        return (0.0, 1.0 + 0.13 * s, 1.0 - 0.12 * s, 0.45 * (1.0 - t2 / 0.045))
    t2b = t2 - 0.045
    if t2b < b2_dur:
        u = t2b / b2_dur
        y_off = -4.0 * b2_h * u * (1.0 - u)
        return (y_off, 1.0, 1.0, 0.0)
    t3 = t2b - b2_dur
    if t3 < 0.04:
        s = math.sin((t3 / 0.04) * math.pi)
        return (0.0, 1.0 + 0.05 * s, 1.0 - 0.05 * s, 0.0)
    return (0.0, 1.0, 1.0, 0.0)


# ---------------------------------------------------------------------------
# Vanilla STS2 NinePatch & Color Shader Helpers
# ---------------------------------------------------------------------------
def render_nine_patch(tex: Image.Image, out_w: int, out_h: int,
                      ml: int, mt: int, mr: int, mb: int,
                      border_scale: float = 1.0) -> Image.Image:
    """True Godot-style NinePatchRect scaling preserving crisp corner bevels of vanilla textures."""
    sw, sh = tex.size
    # Clamp margins safely inside source dimensions
    ml = min(ml, sw // 2 - 2)
    mr = min(mr, sw - ml - 2)
    mt = min(mt, sh // 2 - 2)
    mb = min(mb, sh - mt - 2)

    dl = max(1, int(round(ml * border_scale)))
    dr = max(1, int(round(mr * border_scale)))
    dt = max(1, int(round(mt * border_scale)))
    db = max(1, int(round(mb * border_scale)))
    if dl + dr >= out_w:
        k = (out_w - 2) / max(1, dl + dr)
        dl, dr = max(1, int(dl * k)), max(1, int(dr * k))
    if dt + db >= out_h:
        k = (out_h - 2) / max(1, dt + db)
        dt, db = max(1, int(dt * k)), max(1, int(db * k))

    dw_mid = max(1, out_w - dl - dr)
    dh_mid = max(1, out_h - dt - db)
    sx = [0, ml, sw - mr, sw]
    sy = [0, mt, sh - mb, sh]
    dx = [0, dl, dl + dw_mid, out_w]
    dy = [0, dt, dt + dh_mid, out_h]

    out = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    for r in range(3):
        for c in range(3):
            cw, ch = dx[c + 1] - dx[c], dy[r + 1] - dy[r]
            if cw <= 0 or ch <= 0:
                continue
            patch = tex.crop((sx[c], sy[r], sx[c + 1], sy[r + 1]))
            if patch.size != (cw, ch):
                patch = patch.resize((cw, ch), Image.Resampling.LANCZOS)
            out.paste(patch, (dx[c], dy[r]))
    return out


def make_filigree_border(tex: Image.Image, out_w: int, out_h: int, corner_scale: float = 0.78) -> Image.Image:
    """Assemble crisp unstretched vanilla relic_inspect_frame.png corners + center diamonds + fine gold hairlines."""
    sw, sh = tex.size  # 408x408
    cs = 90  # clean corner square excluding center double-diamond
    dcs = max(24, int(round(cs * corner_scale)))
    out = Image.new("RGBA", (out_w, out_h), (0, 0, 0, 0))
    # 4 unstretched native vanilla corners
    tl = tex.crop((0, 0, cs, cs)).resize((dcs, dcs), Image.Resampling.LANCZOS)
    tr = tex.crop((sw - cs, 0, sw, cs)).resize((dcs, dcs), Image.Resampling.LANCZOS)
    bl = tex.crop((0, sh - cs, cs, sh)).resize((dcs, dcs), Image.Resampling.LANCZOS)
    br = tex.crop((sw - cs, sh - cs, sw, sh)).resize((dcs, dcs), Image.Resampling.LANCZOS)
    out.alpha_composite(tl, (0, 0))
    out.alpha_composite(tr, (out_w - dcs, 0))
    out.alpha_composite(bl, (0, out_h - dcs))
    out.alpha_composite(br, (out_w - dcs, out_h - dcs))

    # Native center double-diamond ornaments (unstretched!)
    dh = max(20, int(round(56 * corner_scale)))
    dw = max(28, int(round(88 * corner_scale)))
    top_mid = tex.crop((sw // 2 - 44, 0, sw // 2 + 44, 56)).resize((dw, dh), Image.Resampling.LANCZOS)
    bot_mid = tex.crop((sw // 2 - 44, sh - 56, sw // 2 + 44, sh)).resize((dw, dh), Image.Resampling.LANCZOS)
    l_mid = tex.crop((0, sh // 2 - 44, 56, sh // 2 + 44)).resize((dh, dw), Image.Resampling.LANCZOS)
    r_mid = tex.crop((sw - 56, sh // 2 - 44, sw, sh // 2 + 44)).resize((dh, dw), Image.Resampling.LANCZOS)

    # Connect with crisp fine gold lines aligned to the corner strokes (approx offset 26/408*cs -> 25*scale)
    off = max(8, int(round(27 * corner_scale)))
    d = ImageDraw.Draw(out)
    col = (232, 190, 86, 232)
    lw = max(2, int(round(2.4 * corner_scale)))
    # Top & bottom hairlines flanking unstretched center diamond
    if out_w > dcs * 2 + dw + 24:
        d.line([(dcs - 4, off), (out_w // 2 - dw // 2 + 4, off)], fill=col, width=lw)
        d.line([(out_w // 2 + dw // 2 - 4, off), (out_w - dcs + 4, off)], fill=col, width=lw)
        d.line([(dcs - 4, out_h - off), (out_w // 2 - dw // 2 + 4, out_h - off)], fill=col, width=lw)
        d.line([(out_w // 2 + dw // 2 - 4, out_h - off), (out_w - dcs + 4, out_h - off)], fill=col, width=lw)
        out.alpha_composite(top_mid, (out_w // 2 - dw // 2, 0))
        out.alpha_composite(bot_mid, (out_w // 2 - dw // 2, out_h - dh))
    else:
        d.line([(dcs - 4, off), (out_w - dcs + 4, off)], fill=col, width=lw)
        d.line([(dcs - 4, out_h - off), (out_w - dcs + 4, out_h - off)], fill=col, width=lw)
    # Left & right hairlines
    if out_h > dcs * 2 + dw + 24:
        d.line([(off, dcs - 4), (off, out_h // 2 - dw // 2 + 4)], fill=col, width=lw)
        d.line([(off, out_h // 2 + dw // 2 - 4), (off, out_h - dcs + 4)], fill=col, width=lw)
        d.line([(out_w - off, dcs - 4), (out_w - off, out_h // 2 - dw // 2 + 4)], fill=col, width=lw)
        d.line([(out_w - off, out_h // 2 + dw // 2 - 4), (out_w - off, out_h - dcs + 4)], fill=col, width=lw)
        out.alpha_composite(l_mid, (0, out_h // 2 - dw // 2))
        out.alpha_composite(r_mid, (out_w - dh, out_h // 2 - dw // 2))
    else:
        d.line([(off, dcs - 4), (off, out_h - dcs + 4)], fill=col, width=lw)
        d.line([(out_w - off, dcs - 4), (out_w - off, out_h - dcs + 4)], fill=col, width=lw)
    return out


def make_vanilla_hover_tip_box(hover_tex: Image.Image, w: int, h: int,
                               border_scale: float = 0.85,
                               tint_mul: tuple[float, float, float] | None = None,
                               opacity: float = 0.97,
                               drop_shadow: bool = True) -> Image.Image:
    """Render genuine STS2 images/ui/hover_tip.png (320x96) NinePatch with optional shadow."""
    # Actual opaque margins inside hover_tip.png (320x96) have clean beveled rim ~24px
    box = render_nine_patch(hover_tex, w, h, ml=28, mt=26, mr=28, mb=26, border_scale=border_scale)
    arr = np.array(box, dtype=np.float32)
    if tint_mul is not None:
        arr[:, :, 0] *= tint_mul[0]
        arr[:, :, 1] *= tint_mul[1]
        arr[:, :, 2] *= tint_mul[2]
    arr[:, :, 3] *= opacity
    box = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    if not drop_shadow:
        return box
    pad = 16
    out = Image.new("RGBA", (w + pad * 2, h + pad * 2), (0, 0, 0, 0))
    sh_a = Image.new("L", out.size, 0)
    sh_a.paste(box.split()[3], (pad + 4, pad + 8))
    sh_a = sh_a.filter(ImageFilter.GaussianBlur(7))
    sh = Image.new("RGBA", out.size, (0, 0, 0, 0))
    sh.putalpha(Image.fromarray((np.array(sh_a, np.float32) * 0.62).astype(np.uint8)))
    out = Image.alpha_composite(out, sh)
    out.alpha_composite(box, (pad, pad))
    return out


def hsv_recolor_rgba(img: Image.Image, target_hue_deg: float | None,
                     sat_mul: float = 1.0, val_mul: float = 1.0) -> Image.Image:
    """Replicate STS2's card-frame HSV material shader cleanly on RGBA atlas sprites."""
    arr = np.array(img.convert("RGBA"), dtype=np.uint8)
    rgb = arr[:, :, :3]
    alpha = arr[:, :, 3]
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV).astype(np.float32)
    if target_hue_deg is not None:
        # OpenCV H in [0..179] represents [0..358] deg; only shift moderately saturated pixels
        mask = hsv[:, :, 1] > 28.0
        hsv[:, :, 0][mask] = (target_hue_deg * 0.5) % 180.0
    hsv[:, :, 1] = np.clip(hsv[:, :, 1] * sat_mul, 0, 255)
    hsv[:, :, 2] = np.clip(hsv[:, :, 2] * val_mul, 0, 255)
    out_rgb = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2RGB)
    return Image.fromarray(np.dstack([out_rgb, alpha]), "RGBA")


def draw_rich_sts_text(draw: ImageDraw.ImageDraw, x: int, y: int, max_w: int,
                       markup: str, font: ImageFont.FreeTypeFont,
                       line_h: int = 38, default_col=COL_VANILLA_CREAM,
                       shadow: bool = True) -> int:
    """Render authentic STS2 [gold]...[/gold] and [blue]...[/blue] wrapped rich text."""
    # Tokenize into (text, color) runs
    tokens: list[tuple[str, tuple]] = []
    pat = re.compile(r"\[(gold|blue)\](.*?)\[/\1\]")
    pos = 0
    for m in pat.finditer(markup):
        if m.start() > pos:
            tokens.append((markup[pos : m.start()], default_col))
        col = COL_VANILLA_GOLD if m.group(1) == "gold" else COL_VANILLA_BLUE
        tokens.append((m.group(2), col))
        pos = m.end()
    if pos < len(markup):
        tokens.append((markup[pos:], default_col))

    # Character-level wrap with Chinese kinsoku (never leave closing punctuation starting a new line!)
    no_line_start = set("，。、；：！？）》】」』”’·.,;:!?)")
    cx, cy = float(x), float(y)
    lines = 1
    for txt, col in tokens:
        for ch in txt:
            if ch == "\n":
                cx = float(x)
                cy += line_h
                lines += 1
                continue
            cw = draw.textlength(ch, font=font)
            if cx + cw > x + max_w and cx > x and ch not in no_line_start:
                cx = float(x)
                cy += line_h
                lines += 1
            if shadow:
                draw.text((cx + 2, cy + 2), ch, font=font, fill=(0, 0, 0, 175))
            draw.text((cx, cy), ch, font=font, fill=col + (255,))
            cx += cw
    return lines


# ---------------------------------------------------------------------------
# Fast Font & Typography Overlay Builders (Official STS2 Fonts!)
# ---------------------------------------------------------------------------
_FONT_CACHE: dict[tuple, ImageFont.FreeTypeFont] = {}


def get_font(path: str, size: int, weight: int | None = None) -> ImageFont.FreeTypeFont:
    key = (path, size, weight)
    if key not in _FONT_CACHE:
        f = ImageFont.truetype(path, size)
        if weight is not None:
            try:
                f.set_variation_by_axes([weight])
            except Exception:
                pass
        _FONT_CACHE[key] = f
    return _FONT_CACHE[key]


def draw_tracked_text(draw: ImageDraw.ImageDraw, x: float, y: float, text: str,
                      font: ImageFont.FreeTypeFont, fill: tuple, tracking: float = 0.0,
                      anchor_center: bool = False) -> float:
    widths = [draw.textlength(ch, font=font) for ch in text]
    total = sum(widths) + max(0, len(text) - 1) * tracking
    cx = x - total * 0.5 if anchor_center else x
    for ch, cw in zip(text, widths):
        draw.text((cx, y), ch, font=font, fill=fill)
        cx += cw + tracking
    return total


def make_gold_foil_text_layer(size: tuple[int, int], text: str, font: ImageFont.FreeTypeFont,
                              cx: int, cy: int, tracking: float = 0.0,
                              glow_radius: int = 14, shadow_dy: int = 5,
                              top_col=COL_GOLD_HI, mid_col=COL_VANILLA_GOLD, bot_col=COL_GOLD_LO,
                              glow_col=(14, 10, 6)) -> Image.Image:
    w, h = size
    mask = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(mask)
    bbox = md.textbbox((0, 0), text, font=font)
    th = bbox[3] - bbox[1]
    ty = cy - th * 0.5 - bbox[1]
    draw_tracked_text(md, cx, ty, text, font, 255, tracking=tracking, anchor_center=True)

    halo = mask.filter(ImageFilter.GaussianBlur(glow_radius))
    halo_img = Image.new("RGBA", (w, h), glow_col + (0,))
    halo_img.putalpha(Image.fromarray(np.clip(np.array(halo, np.float32) * 1.4, 0, 255).astype(np.uint8)))
    out = halo_img

    gbloom = mask.filter(ImageFilter.GaussianBlur(max(4, glow_radius // 2)))
    gb_img = Image.new("RGBA", (w, h), (242, 198, 90, 0))
    gb_img.putalpha(Image.fromarray(np.clip(np.array(gbloom, np.float32) * 0.36, 0, 255).astype(np.uint8)))
    out = Image.alpha_composite(out, gb_img)

    shad_mask = Image.new("L", (w, h), 0)
    shad_mask.paste(mask, (0, shadow_dy))
    shad_mask = shad_mask.filter(ImageFilter.GaussianBlur(3))
    sh_img = Image.new("RGBA", (w, h), (4, 6, 10, 0))
    sh_img.putalpha(Image.fromarray(np.clip(np.array(shad_mask, np.float32) * 0.80, 0, 255).astype(np.uint8)))
    out = Image.alpha_composite(out, sh_img)

    m_arr = np.array(mask, dtype=np.uint8)
    ys = np.where(m_arr.max(axis=1) > 0)[0]
    y0, y1 = (int(ys[0]), int(ys[-1])) if len(ys) else (0, h - 1)
    span = max(1, y1 - y0)
    grad = np.zeros((h, 1, 3), dtype=np.uint8)
    yy = np.clip((np.arange(h) - y0) / span, 0.0, 1.0)
    for c in range(3):
        hi, mi, lo = top_col[c], mid_col[c], bot_col[c]
        col = np.where(yy < 0.48, hi + (mi - hi) * (yy / 0.48),
                       mi + (lo - mi) * ((yy - 0.48) / 0.52))
        sheen = np.exp(-((yy - 0.16) / 0.10) ** 2) * 26.0
        grad[:, 0, c] = np.clip(col + sheen, 0, 255).astype(np.uint8)
    rgb = np.broadcast_to(grad, (h, w, 3)).copy()
    return Image.alpha_composite(out, Image.fromarray(np.dstack([rgb, m_arr]), mode="RGBA"))


def pil_rgba_to_roi(img: Image.Image) -> tuple[int, int, np.ndarray, np.ndarray]:
    arr = np.array(img, dtype=np.uint8)
    a = arr[:, :, 3]
    ys = np.where(a.max(axis=1) > 0)[0]
    xs = np.where(a.max(axis=0) > 0)[0]
    if len(ys) == 0 or len(xs) == 0:
        return (0, 0, np.zeros((1, 1, 3), np.uint8), np.zeros((1, 1, 1), np.float32))
    y0, y1 = int(ys[0]), int(ys[-1]) + 1
    x0, x1 = int(xs[0]), int(xs[-1]) + 1
    return (x0, y0, arr[y0:y1, x0:x1, :3].copy(), (a[y0:y1, x0:x1].astype(np.float32) / 255.0)[:, :, None])


def blit_roi(frame: np.ndarray, roi: tuple[int, int, np.ndarray, np.ndarray],
             dx: int = 0, dy: int = 0, alpha: float = 1.0) -> None:
    if alpha <= 0.002:
        return
    x0, y0, rgb, af = roi
    rh, rw = rgb.shape[:2]
    fx0, fy0 = x0 + dx, y0 + dy
    sx0, sy0 = max(0, -fx0), max(0, -fy0)
    dx0, dy0 = max(0, fx0), max(0, fy0)
    dx1, dy1 = min(W, fx0 + rw), min(H, fy0 + rh)
    if dx1 <= dx0 or dy1 <= dy0:
        return
    sx1, sy1 = sx0 + (dx1 - dx0), sy0 + (dy1 - dy0)
    a = af[sy0:sy1, sx0:sx1] if alpha >= 0.999 else af[sy0:sy1, sx0:sx1] * np.float32(alpha)
    out = frame[dy0:dy1, dx0:dx1].astype(np.float32) * (1.0 - a) + rgb[sy0:sy1, sx0:sx1].astype(np.float32) * a
    frame[dy0:dy1, dx0:dx1] = np.clip(out, 0, 255).astype(np.uint8)


def blit_rgba_arr(frame: np.ndarray, rgba: np.ndarray, x: int, y: int, alpha: float = 1.0) -> None:
    if alpha <= 0.002:
        return
    rh, rw = rgba.shape[:2]
    dx0, dy0 = max(0, x), max(0, y)
    dx1, dy1 = min(W, x + rw), min(H, y + rh)
    if dx1 <= dx0 or dy1 <= dy0:
        return
    sx0, sy0 = dx0 - x, dy0 - y
    patch = rgba[sy0 : sy0 + (dy1 - dy0), sx0 : sx0 + (dx1 - dx0)]
    a = (patch[:, :, 3:4].astype(np.float32) / 255.0) * np.float32(alpha)
    dst = frame[dy0:dy1, dx0:dx1].astype(np.float32)
    frame[dy0:dy1, dx0:dx1] = np.clip(dst * (1.0 - a) + patch[:, :, :3].astype(np.float32) * a, 0, 255).astype(np.uint8)


def blit_additive_sprite(frame: np.ndarray, gray_f32: np.ndarray, cx: int, cy: int,
                         size: int, color: tuple[float, float, float], intensity: float) -> None:
    if intensity <= 0.005 or size < 2:
        return
    sp = cv2.resize(gray_f32, (size, size), interpolation=cv2.INTER_LINEAR)
    x0, y0 = cx - size // 2, cy - size // 2
    dx0, dy0 = max(0, x0), max(0, y0)
    dx1, dy1 = min(W, x0 + size), min(H, y0 + size)
    if dx1 <= dx0 or dy1 <= dy0:
        return
    sub = sp[dy0 - y0 : dy1 - y0, dx0 - x0 : dx1 - x0][:, :, None]
    col = np.array(color, dtype=np.float32) * intensity
    frame[dy0:dy1, dx0:dx1] = np.clip(frame[dy0:dy1, dx0:dx1].astype(np.float32) + sub * col, 0, 255).astype(np.uint8)


def tint_alpha_image(im: Image.Image, target_h: int, top_col=COL_GOLD_HI, bot_col=COL_GOLD_LO,
                     glow_col=(244, 198, 98), glow_r: int = 16) -> Image.Image:
    im = im.convert("RGBA")
    nw = int(round(im.width * (target_h / im.height)))
    im = im.resize((nw, target_h), Image.Resampling.LANCZOS)
    pad = glow_r * 2 + 6
    canvas_a = Image.new("L", (nw + pad * 2, target_h + pad * 2), 0)
    canvas_a.paste(im.split()[3], (pad, pad))

    shad = canvas_a.filter(ImageFilter.GaussianBlur(glow_r))
    sh_img = Image.new("RGBA", canvas_a.size, (6, 8, 12, 0))
    sh_img.putalpha(Image.fromarray(np.clip(np.array(shad, np.float32) * 0.90, 0, 255).astype(np.uint8)))

    aura = canvas_a.filter(ImageFilter.GaussianBlur(max(2, glow_r // 2 + 3)))
    au_img = Image.new("RGBA", canvas_a.size, glow_col + (0,))
    au_img.putalpha(Image.fromarray(np.clip(np.array(aura, np.float32) * 0.42, 0, 255).astype(np.uint8)))

    cw, ch = canvas_a.size
    yy = np.clip((np.arange(ch) - pad) / max(1, target_h), 0.0, 1.0)
    grad = np.zeros((ch, cw, 3), dtype=np.uint8)
    for c in range(3):
        grad[:, :, c] = np.clip((top_col[c] + (bot_col[c] - top_col[c]) * yy)[:, None], 0, 255).astype(np.uint8)
    fg = Image.fromarray(np.dstack([grad, np.array(canvas_a)]), "RGBA")
    return Image.alpha_composite(Image.alpha_composite(sh_img, au_img), fg)


def draw_brass_rule(draw: ImageDraw.ImageDraw, cx: int, y: int, half_len: int,
                    color=(239, 200, 81, 225), diamond: int = 6) -> None:
    for dx in range(-half_len, half_len + 1):
        frac = 1.0 - (abs(dx) / max(1, half_len)) ** 1.6
        a = int(color[3] * frac)
        if abs(dx) > diamond + 4:
            draw.line([(cx + dx, y), (cx + dx, y + 1)], fill=color[:3] + (a,))
    pts = [(cx, y - diamond), (cx + diamond, y), (cx, y + diamond), (cx - diamond, y)]
    draw.polygon(pts, fill=COL_GOLD_HI + (color[3],))


def make_reward_banner_header(banner_tex: Image.Image, cn: str, en_sub: str,
                              banner_w: int = 920, banner_h: int = 138, top_y: int = 16) -> tuple:
    """Official vanilla STS2 reward_banner.png parchment ribbon holding Chinese header + subtitle."""
    im = Image.new("RGBA", (W, top_y + banner_h + 64), (0, 0, 0, 0))
    # Subtle drop shadow under parchment banner
    bn = banner_tex.resize((banner_w, banner_h), Image.Resampling.LANCZOS)
    bx = (W - banner_w) // 2
    sh_a = Image.new("L", im.size, 0)
    sh_a.paste(bn.split()[3], (bx, top_y + 10))
    sh_a = sh_a.filter(ImageFilter.GaussianBlur(9))
    sh = Image.new("RGBA", im.size, (0, 0, 0, 0))
    sh.putalpha(Image.fromarray((np.array(sh_a, np.float32) * 0.65).astype(np.uint8)))
    im = Image.alpha_composite(im, sh)
    im.alpha_composite(bn, (bx, top_y))

    d = ImageDraw.Draw(im)
    f_cn = get_font(FONT_STS_ZHS_B, 41)
    ty_cn = top_y + int(round(banner_h * 0.14))  # reward_banner.png arches upward in center!
    # Warm dark espresso-ink lettering directly on parchment ribbon (just like vanilla STS2!)
    draw_tracked_text(d, W // 2, ty_cn + 2, cn, f_cn, (255, 240, 200, 120), tracking=4.2, anchor_center=True)
    draw_tracked_text(d, W // 2, ty_cn, cn, f_cn, (36, 26, 18, 250), tracking=4.2, anchor_center=True)
    # Crisp tracked English sub-label right beneath the ribbon
    f_en = get_font(FONT_STS_KREON_B, 20)
    draw_tracked_text(d, W // 2 + 1, top_y + banner_h + 7, en_sub.upper(), f_en,
                      (0, 0, 0, 210), tracking=3.4, anchor_center=True)
    draw_tracked_text(d, W // 2, top_y + banner_h + 5, en_sub.upper(), f_en,
                      COL_GOLD_HI + (242,), tracking=3.4, anchor_center=True)
    return pil_rgba_to_roi(im)


def build_lower_third_vanilla(hover_tex: Image.Image, cn_title: str, en_sub: str,
                              tag: str | None = None, accent_col: tuple = COL_VANILLA_GOLD,
                              align_bottom_y: int = 1022) -> tuple:
    """Authentic STS2 lower-third badge built directly on vanilla hover_tip.png NinePatch."""
    f_cn = get_font(FONT_STS_ZHS_B, 38)
    f_en = get_font(FONT_STS_KREON_R, 17)
    f_tag = get_font(FONT_STS_ZHS_B, 16)
    tmp_d = ImageDraw.Draw(Image.new("RGBA", (10, 10)))
    w_cn = tmp_d.textlength(cn_title, font=f_cn)
    w_en = tmp_d.textlength(en_sub.upper(), font=f_en) + len(en_sub) * 2.0
    w_tag = (tmp_d.textlength(tag, font=f_tag) + 22) if tag else 0
    box_w = int(min(W - 140, max(w_cn, w_en, w_tag) + 84))
    box_h = 118 if tag else 96
    box = make_vanilla_hover_tip_box(hover_tex, box_w, box_h, border_scale=0.68, opacity=0.90)
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bx = 56
    by = align_bottom_y - box.height
    im.alpha_composite(box, (bx, by))
    d = ImageDraw.Draw(im)
    ix = bx + 44
    iy = by + 26
    # Subtle left accent trim inside the vanilla beveled frame
    d.rectangle([bx + 29, iy + 2, bx + 34, by + box_h - 4], fill=accent_col + (240,))
    if tag:
        d.text((ix + 1, iy + 1), tag, font=f_tag, fill=(0, 0, 0, 190))
        d.text((ix, iy), tag, font=f_tag, fill=accent_col + (250,))
        iy += 24
    d.text((ix + 2, iy + 2), cn_title, font=f_cn, fill=(0, 0, 0, 210))
    d.text((ix, iy), cn_title, font=f_cn, fill=COL_VANILLA_CREAM + (255,))
    draw_tracked_text(d, ix + 1, iy + 49, en_sub.upper(), f_en, (0, 0, 0, 185), tracking=2.0)
    draw_tracked_text(d, ix, iy + 48, en_sub.upper(), f_en, COL_SILVER + (235,), tracking=2.0)
    return pil_rgba_to_roi(im)


def build_top_badge_vanilla(hover_tex: Image.Image, idx_str: str, cn: str, en: str,
                            accent: tuple = COL_VANILLA_GOLD) -> tuple:
    """Live top-left art-movement badge rendered with vanilla hover_tip.png NinePatch."""
    box = make_vanilla_hover_tip_box(hover_tex, 520, 96, border_scale=0.62, opacity=0.92)
    d = ImageDraw.Draw(box)
    f_idx = get_font(FONT_STS_KREON_B, 38)
    f_cn = get_font(FONT_STS_ZHS_B, 32)
    f_en = get_font(FONT_STS_KREON_R, 15)
    d.text((40, 35), idx_str, font=f_idx, fill=(0, 0, 0, 190))
    d.text((38, 33), idx_str, font=f_idx, fill=accent + (255,))
    d.line([(98, 32), (98, 86)], fill=accent + (165,), width=2)
    d.text((117, 29), cn, font=f_cn, fill=(0, 0, 0, 195))
    d.text((115, 27), cn, font=f_cn, fill=COL_VANILLA_CREAM + (255,))
    draw_tracked_text(d, 116, 70, en.upper(), f_en, COL_SILVER + (232,), tracking=1.9)
    rx, ry, rgb, af = pil_rgba_to_roi(box)
    return (rx + 42, ry + 32, rgb, af)


def build_centered_poetic_roi(cn_line: str, en_line: str, y_center: int = 880,
                              cn_size: int = 44) -> tuple:
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    f_cn = get_font(FONT_STS_ZHS_B, cn_size)
    f_en = get_font(FONT_STS_SPECTRAL_B, 19)
    sh = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    draw_tracked_text(sd, W // 2, y_center - 32, cn_line, f_cn, (0, 0, 0, 235), tracking=6.0, anchor_center=True)
    draw_tracked_text(sd, W // 2, y_center + 38, en_line.upper(), f_en, (0, 0, 0, 215), tracking=4.8, anchor_center=True)
    sh = sh.filter(ImageFilter.GaussianBlur(7))
    im = Image.alpha_composite(im, sh)
    d = ImageDraw.Draw(im)
    draw_tracked_text(d, W // 2, y_center - 34, cn_line, f_cn, COL_VANILLA_CREAM + (252,), tracking=6.0, anchor_center=True)
    draw_brass_rule(d, W // 2, y_center + 28, 200, color=COL_VANILLA_GOLD + (195,), diamond=4)
    draw_tracked_text(d, W // 2, y_center + 37, en_line.upper(), f_en, COL_GOLD_HI + (232,), tracking=4.8, anchor_center=True)
    return pil_rgba_to_roi(im)


# ---------------------------------------------------------------------------
# Authentic Vanilla STS2 Card Assembler (from ui_atlas_0/1.png!)
# ---------------------------------------------------------------------------
class VanillaCardBuilder:
    def __init__(self, vanilla_root: Path):
        u0 = Image.open(vanilla_root / "images/atlases/ui_atlas_0.png").convert("RGBA")
        u1 = Image.open(vanilla_root / "images/atlases/ui_atlas_1.png").convert("RGBA")
        self.frames = {
            "attack": u0.crop((1320, 83, 1320 + 598, 83 + 844)),
            "skill":  u0.crop((1221, 929, 1221 + 598, 929 + 844)),
            "power":  u0.crop((621, 929, 621 + 598, 929 + 844)),
            "quest":  u0.crop((719, 83, 719 + 599, 83 + 844)),
        }
        self.borders = {
            "attack": u1.crop((1329, 1, 1329 + 551, 1 + 420)),
            "skill":  u1.crop((1313, 423, 1313 + 551, 423 + 420)),
            "power":  u1.crop((674, 148, 674 + 551, 148 + 420)),
        }
        self.banner = u1.crop((674, 1, 674 + 653, 1 + 145))
        self.plaque = u0.crop((197, 1948, 197 + 123, 1948 + 75))
        self.orbs = {
            "ironclad":  u0.crop((1440, 1948, 1440 + 74, 1948 + 74)),
            "silent":    u1.crop((1182, 630, 1182 + 74, 630 + 74)),
            "defect":    u1.crop((237, 879, 237 + 71, 879 + 72)),
            "colorless": u1.crop((237, 953, 237 + 71, 953 + 71)),
            "quest":     u1.crop((1866, 829, 1866 + 74, 829 + 74)),
        }

    def build_card(self, portrait_path: Path, title_cn: str, type_cn: str, desc_markup: str,
                   card_type: str, pool: str, rarity: str, cost_str: str | None,
                   out_h: int = 490) -> np.ndarray:
        """Assemble a razor-sharp native STS2 card (canvas 680x900 scaled cleanly to out_h)."""
        cw, ch = 680, 900
        cx, cy = cw // 2, ch // 2 + 12
        im = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))

        # Pool HSV tint matching vanilla STS2 class frame materials (card.tscn coords ×2)
        if card_type == "quest":
            frame_img = self.frames["quest"]
        else:
            raw_f = self.frames[card_type]
            if pool == "silent":
                frame_img = hsv_recolor_rgba(raw_f, 142.0, sat_mul=0.82, val_mul=0.86)
            elif pool == "defect":
                frame_img = hsv_recolor_rgba(raw_f, 206.0, sat_mul=0.88, val_mul=0.92)
            elif pool == "ironclad":
                frame_img = raw_f
            elif pool == "event":
                frame_img = hsv_recolor_rgba(raw_f, 44.0, sat_mul=0.30, val_mul=0.88)
            else:  # token / colorless
                frame_img = hsv_recolor_rgba(raw_f, 210.0, sat_mul=0.14, val_mul=0.86)

        # Rarity HSV tint for banner & portrait border (base sprite is Uncommon cyan ~190°)
        def tint_rarity(sp: Image.Image) -> Image.Image:
            if rarity == "rare":
                return hsv_recolor_rgba(sp, 44.0, sat_mul=0.98, val_mul=1.06)
            if rarity == "uncommon":
                return sp
            if rarity == "quest":
                return hsv_recolor_rgba(sp, 36.0, sat_mul=0.45, val_mul=0.86)
            if rarity == "event":
                return hsv_recolor_rgba(sp, 154.0, sat_mul=0.62, val_mul=0.94)
            return hsv_recolor_rgba(sp, 200.0, sat_mul=0.12, val_mul=0.90)  # common/token

        # 1) Soft card drop shadow
        sh_a = Image.new("L", (cw, ch), 0)
        sh_a.paste(frame_img.split()[3], (cx - frame_img.width // 2 + 8, cy - frame_img.height // 2 + 16))
        sh_a = sh_a.filter(ImageFilter.GaussianBlur(14))
        sh = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
        sh.putalpha(Image.fromarray((np.array(sh_a, np.float32) * 0.72).astype(np.uint8)))
        im = Image.alpha_composite(im, sh)

        # 2) Portrait (card.tscn: -125..-168 to 125..22 -> ×2 = 500x380 centered at y = cy - 146)
        pw, ph = 504, 384
        art = Image.open(portrait_path).convert("RGB").resize((pw, ph), Image.Resampling.LANCZOS)
        im.paste(art, (cx - pw // 2, cy - 336))

        # 3) Card frame (598x844 centered at cx, cy)
        im.alpha_composite(frame_img, (cx - frame_img.width // 2, cy - frame_img.height // 2))

        # 4) Portrait border (for non-quest types)
        if card_type in self.borders:
            pb = tint_rarity(self.borders[card_type])
            im.alpha_composite(pb, (cx - pb.width // 2, cy - 330))

        # 5) Type plaque right under portrait (subtle neutral warm stone tint matching vanilla STS2)
        pl = hsv_recolor_rgba(self.plaque, None, sat_mul=0.16, val_mul=1.08).resize((164, 58), Image.Resampling.LANCZOS)
        im.alpha_composite(pl, (cx - pl.width // 2, cy + 44))

        # 6) Title banner across top
        bn = tint_rarity(self.banner)
        im.alpha_composite(bn, (cx - bn.width // 2, cy - 418))

        # 7) Energy orb top-left (if playable)
        d = ImageDraw.Draw(im)
        if cost_str is not None:
            orb = self.orbs.get(pool, self.orbs["colorless"]).resize((118, 118), Image.Resampling.LANCZOS)
            ox, oy = cx - 296 - 24, cy - 412 - 14
            im.alpha_composite(orb, (ox, oy))
            d = ImageDraw.Draw(im)
            f_cost = get_font(FONT_STS_KREON_B, 64)
            draw_tracked_text(d, ox + 59 + 3, oy + 20 + 3, cost_str, f_cost, (0, 0, 0, 210), anchor_center=True)
            draw_tracked_text(d, ox + 59, oy + 20, cost_str, f_cost, (255, 249, 232, 255), anchor_center=True)

        # 8) Card title centered cleanly inside arched banner ribbon
        f_title = get_font(FONT_STS_ZHS_B, 40 if len(title_cn) <= 6 else 33)
        ty_title = cy - 404 if len(title_cn) <= 6 else cy - 398
        draw_tracked_text(d, cx + 2, ty_title + 2, title_cn, f_title, (0, 0, 0, 200), tracking=1.0, anchor_center=True)
        draw_tracked_text(d, cx, ty_title, title_cn, f_title, (255, 250, 236, 255), tracking=1.0, anchor_center=True)

        # 9) Card type inside plaque
        f_type = get_font(FONT_STS_ZHS_B, 25)
        draw_tracked_text(d, cx, cy + 56, type_cn, f_type, (42, 34, 24, 245), anchor_center=True)

        # 10) Description rich text inside card box (with exact [gold]/[blue] coloring!)
        f_desc = get_font(FONT_STS_ZHS_M, 30)
        draw_rich_sts_text(d, cx - 222, cy + 144, 444, desc_markup, f_desc, line_h=44, shadow=True)

        out_w = int(round(cw * (out_h / ch)))
        im = im.resize((out_w, out_h), Image.Resampling.LANCZOS)
        return np.array(im, dtype=np.uint8)


# ---------------------------------------------------------------------------
# Atmospheric Layers & Optical FX (Using Vanilla VFX Sprites!)
# ---------------------------------------------------------------------------
def make_vignette_mask(strength: float = 0.36) -> np.ndarray:
    yy = np.linspace(-1.0, 1.0, H, dtype=np.float32)[:, None]
    xx = np.linspace(-1.0, 1.0, W, dtype=np.float32)[None, :]
    r2 = (xx * xx) * 0.85 + (yy * yy) * 1.15
    v = 1.0 - strength * np.clip((r2 - 0.38) / 1.15, 0.0, 1.0) ** 1.65
    return v[:, :, None]


def make_bottom_scrim() -> np.ndarray:
    yy = np.linspace(0.0, 1.0, H, dtype=np.float32)
    a = np.clip((yy - 0.75) / 0.25, 0.0, 1.0) ** 1.6 * 0.44
    return (1.0 - a)[:, None, None]


class VanillaParticleField:
    """Floating golden embers rendered using genuine vanilla STS2 globby_spark.png sprite."""
    def __init__(self, spark_path: Path, count: int = 52, seed: int = 300):
        rng = np.random.default_rng(seed)
        sp_im = Image.open(spark_path).convert("RGBA")
        # Use luminance * alpha as smooth additive mask
        a = np.array(sp_im, dtype=np.float32) / 255.0
        base_mask = a[:, :, :3].mean(axis=2) * a[:, :, 3]
        self.x0 = rng.uniform(0, W, count)
        self.y0 = rng.uniform(0, H, count)
        self.vx = rng.uniform(-18.0, 26.0, count)
        self.vy = rng.uniform(-34.0, -10.0, count)
        self.amp = rng.uniform(8.0, 28.0, count)
        self.freq = rng.uniform(0.35, 1.1, count)
        self.phase = rng.uniform(0, math.tau, count)
        self.sizes = rng.choice([9, 13, 17, 23, 31], size=count, p=[0.28, 0.32, 0.22, 0.12, 0.06])
        self.bright = rng.uniform(0.28, 0.78, count)
        self.sprites = {
            s: cv2.resize(base_mask, (s, s), interpolation=cv2.INTER_AREA)[:, :, None]
            for s in (9, 13, 17, 23, 31)
        }

    def draw(self, frame: np.ndarray, t: float, intensity: float = 0.65,
             color: tuple[float, float, float] = (255.0, 218.0, 132.0)) -> None:
        if intensity <= 0.01:
            return
        col = np.array(color, dtype=np.float32)
        for i in range(len(self.x0)):
            px = int((self.x0[i] + self.vx[i] * t + math.sin(t * self.freq[i] + self.phase[i]) * self.amp[i]) % W)
            py = int((self.y0[i] + self.vy[i] * t) % H)
            tw = 0.50 + 0.50 * math.sin(t * (self.freq[i] * 2.4) + self.phase[i] * 1.7)
            a = float(self.bright[i] * tw * intensity)
            s = int(self.sizes[i])
            hs = s // 2
            x0, y0 = px - hs, py - hs
            if x0 < 0 or y0 < 0 or x0 + s > W or y0 + s > H:
                continue
            patch = frame[y0 : y0 + s, x0 : x0 + s].astype(np.float32) + self.sprites[s] * (col * a)
            frame[y0 : y0 + s, x0 : x0 + s] = np.clip(patch, 0, 255).astype(np.uint8)


def ken_burns(src: np.ndarray, zoom: float, pan_x: float = 0.0, pan_y: float = 0.0,
              shake_x: float = 0.0, shake_y: float = 0.0) -> np.ndarray:
    sh, sw = src.shape[:2]
    base_scale = max(W / sw, H / sh) * zoom
    cx_src = sw * 0.5 - pan_x / base_scale
    cy_src = sh * 0.5 - pan_y / base_scale
    M = np.array([
        [base_scale, 0.0, W * 0.5 - cx_src * base_scale + shake_x],
        [0.0, base_scale, H * 0.5 - cy_src * base_scale + shake_y],
    ], dtype=np.float32)
    return cv2.warpAffine(src, M, (W, H), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)


def upscale_sharp_1080(src: np.ndarray, sharpen: float = 0.22) -> np.ndarray:
    if src.shape[1] == W and src.shape[0] == H:
        return src
    up = cv2.resize(src, (W, H), interpolation=cv2.INTER_LANCZOS4)
    if sharpen > 0.0:
        blur = cv2.GaussianBlur(up, (0, 0), 0.9)
        up = cv2.addWeighted(up, 1.0 + sharpen, blur, -sharpen, 0)
    return up


def apply_crt_glitch(frame: np.ndarray, strength: float, seed: int) -> np.ndarray:
    if strength <= 0.01:
        return frame
    out = frame.copy()
    shift = max(1, int(round(18 * strength)))
    out[:, shift:, 0] = frame[:, :-shift, 0]
    out[:, :-shift, 2] = frame[:, shift:, 2]
    rng = np.random.default_rng(seed)
    for _ in range(int(4 + 10 * strength)):
        y = int(rng.integers(0, H - 24))
        bh = int(rng.integers(6, int(18 + 38 * strength)))
        dx = int(rng.integers(-int(46 * strength), int(46 * strength) + 1))
        if dx != 0:
            out[y : y + bh] = np.roll(out[y : y + bh], dx, axis=1)
    out[::3] = (out[::3].astype(np.float32) * (1.0 - 0.16 * strength)).astype(np.uint8)
    return out


def apply_six_blade_shutter(frame: np.ndarray, close_amt: float) -> np.ndarray:
    c = clamp01(close_amt)
    if c <= 0.002:
        return frame
    if c >= 0.995:
        return np.full_like(frame, (8, 10, 14))
    out = frame.copy()
    cx, cy = W * 0.5, H * 0.5
    max_r = math.hypot(cx, cy) * 1.08
    hole_r = max_r * ((1.0 - c) ** 1.45)
    rot = c * 0.78
    hex_pts = [(int(cx + hole_r * math.cos(rot + k * math.tau / 6.0)),
                int(cy + hole_r * math.sin(rot + k * math.tau / 6.0))) for k in range(6)]
    mask = np.full((H, W), 255, dtype=np.uint8)
    cv2.fillPoly(mask, [np.array(hex_pts, dtype=np.int32)], 0)
    out[mask > 0] = (9, 11, 15)
    for k in range(6):
        ang_edge = rot + k * (math.tau / 6.0) + math.pi / 3.0 + 0.18
        p1 = hex_pts[k]
        p2 = (int(p1[0] + max_r * 1.2 * math.cos(ang_edge)),
              int(p1[1] + max_r * 1.2 * math.sin(ang_edge)))
        cv2.line(out, p1, p2, (46, 52, 62), 2, cv2.LINE_AA)
    cv2.polylines(out, [np.array(hex_pts, dtype=np.int32)], True, (76, 86, 100), 2, cv2.LINE_AA)
    return out


def apply_viewfinder_brackets(frame: np.ndarray, alpha: float) -> None:
    if alpha <= 0.02:
        return
    ov = frame.copy()
    col = (226, 232, 238)
    m, ln = 68, 42
    for (x, y, sx, sy) in [(m, m, 1, 1), (W - m, m, -1, 1), (m, H - m, 1, -1), (W - m, H - m, -1, -1)]:
        cv2.line(ov, (x, y), (x + sx * ln, y), col, 2, cv2.LINE_AA)
        cv2.line(ov, (x, y), (x, y + sy * ln), col, 2, cv2.LINE_AA)
    cv2.addWeighted(ov, alpha * 0.42, frame, 1.0 - alpha * 0.42, 0, frame)


def add_anamorphic_flash(frame: np.ndarray, intensity: float,
                         tint: tuple[float, float, float] = (255.0, 232.0, 178.0),
                         cy_frac: float = 0.42) -> np.ndarray:
    a = clamp01(intensity)
    if a <= 0.005:
        return frame
    out = frame.astype(np.float32)
    cy = int(H * cy_frac)
    yy = np.abs(np.arange(H, dtype=np.float32) - cy)
    band = np.exp(-(yy / (28.0 + 180.0 * a)) ** 1.4)[:, None, None]
    col = np.array(tint, dtype=np.float32)[None, None, :]
    out += col * (a * 0.62 + band * a * 0.85)
    return np.clip(out, 0, 255).astype(np.uint8)


def add_cold_doc_grade(frame: np.ndarray, strength: float = 0.30) -> np.ndarray:
    f = frame.astype(np.float32)
    gray = f.mean(axis=2, keepdims=True)
    desat = f * (1.0 - strength) + gray * strength
    desat[:, :, 0] *= 0.94
    desat[:, :, 2] *= 1.06
    return np.clip((desat - 128.0) * 1.08 + 126.0, 0, 255).astype(np.uint8)


def impact_shake(t: float, hits: list[tuple[float, float, float]]) -> tuple[float, float, float]:
    dx = dy = zp = 0.0
    for th, amp, dur in hits:
        dt = t - th
        if 0.0 <= dt < dur:
            env = math.exp(-dt * (7.5 / dur)) * (1.0 - dt / dur)
            dx += math.sin(dt * 92.0) * amp * env
            dy += math.cos(dt * 74.0 + 0.7) * (amp * 0.65) * env
            zp += (amp / 18.0) * 0.020 * env
    return dx, dy, zp


def blit_potion_transformed(frame: np.ndarray, rgba: np.ndarray, cx: float, floor_y: float,
                            base_size: float, sx: float, sy: float, angle_deg: float = 0.0,
                            shadow_alpha: float = 0.55, y_above: float = 0.0) -> None:
    """Blit RGBA potion sprite anchored at its bottom base onto floor_y with oval shadow + squash/stretch."""
    # Draw soft oval contact shadow on floor first (shrinks & fades when bottle is airborne!)
    h_fac = clamp01(1.0 - abs(y_above) / 480.0)
    if shadow_alpha * h_fac > 0.02:
        rx = max(6, int(round(base_size * 0.36 * sx * (0.45 + 0.55 * h_fac))))
        ry = max(3, int(round(base_size * 0.11 * (0.45 + 0.55 * h_fac))))
        sx0, sy0 = max(0, int(cx) - rx - 2), max(0, int(floor_y) - ry - 2)
        sx1, sy1 = min(W, int(cx) + rx + 3), min(H, int(floor_y) + ry + 3)
        if sx1 > sx0 and sy1 > sy0:
            yy, xx = np.mgrid[sy0:sy1, sx0:sx1].astype(np.float32)
            d2 = ((xx - cx) / rx) ** 2 + ((yy - floor_y) / ry) ** 2
            sh = np.exp(-d2 * 2.1) * (shadow_alpha * h_fac)
            frame[sy0:sy1, sx0:sx1] = np.clip(
                frame[sy0:sy1, sx0:sx1].astype(np.float32) * (1.0 - sh[:, :, None]), 0, 255
            ).astype(np.uint8)

    # Bottom-anchored scaled bottle
    nw = max(4, int(round(base_size * sx)))
    nh = max(4, int(round(base_size * sy)))
    if floor_y + y_above - nh > H + 10 or floor_y + y_above < -10:
        return
    sp = cv2.resize(rgba, (nw, nh), interpolation=cv2.INTER_AREA if nw < rgba.shape[1] else cv2.INTER_LANCZOS4)
    if abs(angle_deg) > 0.4:
        pad = int(max(nw, nh) * 0.25)
        canvas = np.zeros((nh + pad * 2, nw + pad * 2, 4), dtype=np.uint8)
        canvas[pad : pad + nh, pad : pad + nw] = sp
        M = cv2.getRotationMatrix2D((nw * 0.5 + pad, nh * 0.5 + pad), angle_deg, 1.0)
        sp = cv2.warpAffine(canvas, M, (canvas.shape[1], canvas.shape[0]),
                            flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
        x0 = int(round(cx - sp.shape[1] * 0.5))
        y0 = int(round(floor_y + y_above - nh - pad + base_size * 0.08))
    else:
        x0 = int(round(cx - nw * 0.5))
        y0 = int(round(floor_y + y_above - nh + base_size * 0.08))
    blit_rgba_arr(frame, sp, x0, y0, alpha=1.0)


# ---------------------------------------------------------------------------
# Lazy Sequence Loader
# ---------------------------------------------------------------------------
class SequenceCache:
    def __init__(self, repo: Path):
        self.repo = repo
        self._lists: dict[str, list[Path]] = {}
        self._last_key: tuple[str, int] | None = None
        self._last_img: np.ndarray | None = None
        self._still_cache: dict[str, np.ndarray] = {}
        self._caps: dict[str, cv2.VideoCapture] = {}
        self._cap_pos: dict[str, int] = {}

    def list_seq(self, rel_dir: str, prefix: str) -> list[Path]:
        key = f"{rel_dir}|{prefix}"
        if key not in self._lists:
            d = self.repo / rel_dir
            fs = [p for p in d.iterdir()
                  if p.is_file() and p.suffix.lower() == ".png"
                  and p.name.startswith(prefix) and re.search(r"\d+\.png$", p.name)]
            fs.sort(key=lambda p: num_key(p.name))
            if not fs:
                raise FileNotFoundError(f"Empty sequence: {d} (prefix={prefix})")
            self._lists[key] = fs
        return self._lists[key]

    def get_seq_frame(self, rel_dir: str, prefix: str, idx: int,
                      to_1080: bool = True, sharpen: float = 0.22) -> np.ndarray:
        fs = self.list_seq(rel_dir, prefix)
        idx = max(0, min(len(fs) - 1, idx))
        k = (f"{rel_dir}|{prefix}|{to_1080}", idx)
        if self._last_key == k and self._last_img is not None:
            return self._last_img
        bgr = cv2.imread(str(fs[idx]), cv2.IMREAD_COLOR)
        if bgr is None:
            raise RuntimeError(f"Failed reading {fs[idx]}")
        rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
        if to_1080 and (rgb.shape[1] != W or rgb.shape[0] != H):
            rgb = upscale_sharp_1080(rgb, sharpen=sharpen)
        self._last_key = k
        self._last_img = rgb
        return rgb

    def get_still(self, rel_path: str, to_1080: bool = False) -> np.ndarray:
        k = f"{rel_path}|{to_1080}"
        if k not in self._still_cache:
            p = Path(rel_path) if Path(rel_path).is_absolute() else (self.repo / rel_path)
            bgr = cv2.imread(str(p), cv2.IMREAD_COLOR)
            if bgr is None:
                raise FileNotFoundError(f"Failed reading still {p}")
            rgb = cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)
            if to_1080:
                rgb = upscale_sharp_1080(rgb, sharpen=0.0)
            self._still_cache[k] = rgb
        return self._still_cache[k]

    def get_video_frame(self, rel_mp4: str, frame_idx: int) -> np.ndarray:
        if rel_mp4 not in self._caps:
            p = self.repo / rel_mp4
            cap = cv2.VideoCapture(str(p))
            if not cap.isOpened():
                raise FileNotFoundError(f"Cannot open video {p}")
            self._caps[rel_mp4] = cap
            self._cap_pos[rel_mp4] = -1
        cap = self._caps[rel_mp4]
        if frame_idx != self._cap_pos[rel_mp4] + 1:
            cap.set(cv2.CAP_PROP_POS_FRAMES, frame_idx)
        ok, bgr = cap.read()
        if not ok:
            cap.set(cv2.CAP_PROP_POS_FRAMES, 0)
            ok, bgr = cap.read()
            frame_idx = 0
        self._cap_pos[rel_mp4] = frame_idx
        return cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB)

    def close(self) -> None:
        for cap in self._caps.values():
            cap.release()
        self._caps.clear()


# ---------------------------------------------------------------------------
# Curated Verified Live Data Tables
# ---------------------------------------------------------------------------
NEW_23_RELICS = [
    "things_gilded_pass.png", "things_star_rail_timetable.png",
    "things_clockwork_finch_overclocked.png", "things_clockwork_finch.png",
    "things_solar_mark.png", "things_lunar_mark.png",
    "things_full_moon_dial.png", "things_eclipse_gnomon.png",
    "things_blur_sundial.png", "things_star_blade.png",
    "things_star_aegis.png", "things_star_mirror.png",
    "things_eccentric_ring.png", "things_silver_cloche.png",
    "things_everlit_wick.png", "things_ember_lamp_oil.png",
    "things_wet_oil_paint.png", "things_lingering_stopper.png",
    "things_one_way_ticket.png", "things_whistle_brass.png",
    "things_ballast_sleeper.png", "things_overrun_ticket.png",
    "things_stuffed_stomach.png",
]

# Spotlighted potions shown inside the exact vanilla STS2 hover_tip.png effect frame!
# Text copied directly from STS2_Things/localization/zhs/potions.json with exact .cs DynamicVar numbers.
POTION_SPOTLIGHTS = [
    (
        "things_merchants_rebate.png",
        "商契半价酿",
        "罕见  ·  共享药水  ·  v3.0.0 新增",
        COL_CYAN,
        "仅可在非战斗中投向[gold]商人[/gold]。使你于该商店购买的下一件商品立减[blue]50%[/blue]（[gold]5折[/gold]），完成一次购买或离开商店后失效。",
        "1 / 3  ·  共 38 瓶全新药水（含 12 款星海特调）",
    ),
    (
        "things_tetra_core_plasma.png",
        "超荷四象浆",
        "稀有  ·  故障机器人  ·  v3.0.0 新增",
        COL_VANILLA_GOLD,
        "依次[gold]生成[/gold][blue]1[/blue]个[gold]闪电[/gold]、[blue]1[/blue]个[gold]冰霜[/gold]、[blue]1[/blue]个[gold]黑暗[/gold]与[blue]1[/blue]个[gold]等离子[/gold]充能球。",
        "2 / 3  ·  21 瓶旧药水全面重绘为原版哑光水粉画风",
    ),
    (
        "things_prism_phial.png",
        "棱镜复刻液",
        "稀有  ·  共享药水  ·  原版画风重绘",
        COL_VANILLA_GOLD,
        "选择你[gold]手牌[/gold]中的一张牌，将这张牌的[blue]2[/blue]张复制品加入你的[gold]手牌[/gold]，它们获得[gold]消耗[/gold]和[gold]虚无[/gold]。",
        "3 / 3  ·  25 瓶池药水 + 13 瓶事件药水（零覆盖原版）",
    ),
]

# Cards assembled using genuine vanilla ui_atlas_{0,1}.png card frames!
# (portrait_rel, title_cn, type_cn, desc_markup, card_type, pool, rarity, cost_str)
VANILLA_SHOWCASE_CARDS = [
    ("silent/things_destroy_evidence.png", "销毁证据", "技能",
     "[gold]保留[/gold] · [gold]狡猾[/gold] · [gold]消耗[/gold]\n本回合你下一次弃置的非狡猾牌将被[gold]消耗[/gold]。",
     "skill", "silent", "uncommon", "1"),
    ("event/things_daylight.png", "白昼", "攻击",
     "造成[blue]12[/blue]点伤害。\n若本回合上一张打出的是技能牌，获得[blue]1[/blue]能量并抽[blue]1[/blue]张牌。",
     "attack", "event", "event", "1"),
    ("event/things_nightfall.png", "长夜", "技能",
     "获得[blue]10[/blue]点[gold]格挡[/gold]。\n若本回合上一张打出的是攻击牌，抽[blue]1[/blue]张牌并获得[blue]1[/blue]层残影。",
     "skill", "event", "event", "1"),
    ("event/things_bound_folio_attack.png", "手订残卷", "攻击",
     "活字装订台[gold]3×4[/gold]模块化自制典籍，共[blue]12[/blue]种印章变体。",
     "attack", "event", "rare", "1"),
    ("event/things_philosopher_stone_card.png", "贤者之石", "技能",
     "[gold]不能被打出[/gold]。\n在战斗牌堆中时，每[blue]2[/blue]回合随机[gold]升级[/gold][blue]1[/blue]张其他牌。",
     "skill", "event", "rare", None),
    ("quest/things_bounty_notice.png", "悬赏令", "任务",
     "[gold]任务牌[/gold] · 标记一名强化精英。\n击败后获得[blue]1[/blue]件[gold]稀有遗物[/gold]与[blue]150[/blue]金币。",
     "quest", "quest", "quest", None),
    ("quest/things_star_blank_quest.png", "未冷的星坯", "任务",
     "[gold]任务牌[/gold] · 在休息处执行[gold]铸星[/gold]，锻造为星坯剑/盾/镜之一。",
     "quest", "quest", "quest", None),
    ("quest/things_stamp_book_quest.png", "错印的集章册", "任务",
     "[gold]任务牌[/gold] · 集齐铁道、走廊与驿站[blue]3[/blue]枚印章，兑换[gold]金边通票[/gold]。",
     "quest", "quest", "quest", None),
    ("token/things_flambe_crepe.png", "火焰朗姆可丽饼", "攻击",
     "餐车[gold]0[/gold]费双刃料理。\n对所有敌人造成[blue]12[/blue]点伤害，将[blue]1[/blue]张[gold]灼伤[/gold]加入手牌。",
     "attack", "token", "common", "0"),
    ("silent/things_soulfysh_disease.png", "异鱼症", "技能",
     "[gold]重做[/gold] · [gold]狡猾[/gold]\n获得[blue]1[/blue]层[gold]无实体[/gold]，将[blue]1[/blue]张唤灵加入手牌。",
     "skill", "silent", "rare", "2"),
    ("defect/things_reuse.png", "再利用", "能力",
     "[gold]重做[/gold] · 每回合将抽到的首张状态牌[gold]变化[/gold]为[gold]燃料[/gold]（移除煤烟）。",
     "power", "defect", "uncommon", "1"),
    ("ironclad/things_collision.png", "对撞", "攻击",
     "[gold]重做[/gold] · [gold]消耗[/gold]\n造成[blue]10[/blue]点伤害，目标失去[blue]2[/blue]点[gold]力量[/gold]。",
     "attack", "ironclad", "uncommon", "1"),
]

# 16 LIVE runtime 3440x1616 event illustrations (STRICTLY from images/events/, ZERO unmerged staged LoRA!)
LIVE_EVENT_FLASH_FILES = [
    "things_starlight_bar_car.png",
    "things_silent_banquet.png",
    "things_three_lying_crows.png",
    "things_sea_signal_switchbox.png",
    "things_gilded_scarab_event.png",
    "things_philosopher_stone_event.png",
    "things_road_not_taken.png",
    "things_volunteers_burden.png",
    "things_rotating_bindery.png",
    "things_unclaimed_freight_02.png",
    "things_train_auction.png",
    "things_bitter_quarrel.png",
    "things_lingering_alembic.png",
    "things_stacked_deck.png",
    "things_half_starry_night.png",
    "things_dawn_dusk_line.png",
]


def make_relic_strip(paths: list[Path], icon_sz: int, gap: int,
                     inspect_frame: Image.Image, highlight_names: set[str]) -> np.ndarray:
    cell = icon_sz + gap
    strip_w = len(paths) * cell
    im = Image.new("RGBA", (strip_w, icon_sz + 52), (0, 0, 0, 0))
    fr_hi = inspect_frame.resize((icon_sz + 36, icon_sz + 36), Image.Resampling.LANCZOS)
    d = ImageDraw.Draw(im)
    for i, p in enumerate(paths):
        x = i * cell + gap // 2
        y = 26
        is_hi = p.name in highlight_names
        # Soft dark slate pedestal medallion
        d.ellipse([x - 8, y - 8, x + icon_sz + 8, y + icon_sz + 8],
                  fill=(24, 30, 42, 210), outline=(COL_VANILLA_GOLD if is_hi else (112, 134, 152)) + (165,), width=2)
        ic = Image.open(p).convert("RGBA").resize((icon_sz, icon_sz), Image.Resampling.LANCZOS)
        im.alpha_composite(ic, (x, y))
        if is_hi:
            im.alpha_composite(fr_hi, (x - 18, y - 18))
    dbl = Image.new("RGBA", (strip_w * 2, im.height), (0, 0, 0, 0))
    dbl.paste(im, (0, 0))
    dbl.paste(im, (strip_w, 0))
    return np.array(dbl, dtype=np.uint8)


def make_framed_stage_backdrop(bg_rgb: np.ndarray, blur_sigma: float = 16.0, darken: float = 0.30) -> np.ndarray:
    rs = cv2.resize(bg_rgb, (W, H), interpolation=cv2.INTER_AREA)
    bl = cv2.GaussianBlur(rs, (0, 0), blur_sigma)
    return np.clip(bl.astype(np.float32) * darken, 0, 255).astype(np.uint8)


def composite_card_vfx_panel(bg_dark: np.ndarray, card_rgb: np.ndarray,
                             filigree_tex: Image.Image, accent: tuple, zoom: float = 1.0) -> np.ndarray:
    out = bg_dark.copy()
    ch, cw = card_rgb.shape[:2]
    sc = min((1540 * zoom) / cw, (730 * zoom) / ch)
    nw, nh = int(round(cw * sc)), int(round(ch * sc))
    rs = cv2.resize(card_rgb, (nw, nh), interpolation=cv2.INTER_LANCZOS4)
    x0, y0 = (W - nw) // 2, (H - nh) // 2 + 22
    sx0, sy0 = max(0, x0 - 20), max(0, y0 - 12)
    sx1, sy1 = min(W, x0 + nw + 20), min(H, y0 + nh + 28)
    out[sy0:sy1, sx0:sx1] = (out[sy0:sy1, sx0:sx1].astype(np.float32) * 0.25).astype(np.uint8)
    dx0, dy0, dx1, dy1 = max(0, x0), max(0, y0), min(W, x0 + nw), min(H, y0 + nh)
    out[dy0:dy1, dx0:dx1] = rs[dy0 - y0 : dy1 - y0, dx0 - x0 : dx1 - x0]
    cv2.rectangle(out, (dx0, dy0), (dx1 - 1, dy1 - 1), accent, 3, cv2.LINE_AA)
    return out


# ---------------------------------------------------------------------------
# Main Trailer Renderer
# ---------------------------------------------------------------------------
class TrailerRenderer:
    def __init__(self, repo: Path):
        self.repo = repo
        self.vanilla = VANILLA_ROOT
        self.seq = SequenceCache(repo)
        self.vig = make_vignette_mask(0.36)
        self.bot_scrim = make_bottom_scrim()

        # Load core genuine vanilla STS2 UI & VFX textures
        self.tex_hover = Image.open(self.vanilla / "images/ui/hover_tip.png").convert("RGBA")
        self.tex_banner = Image.open(self.vanilla / "images/ui/reward_screen/reward_banner.png").convert("RGBA")
        self.tex_panel = Image.open(self.vanilla / "images/ui/reward_screen/reward_panel.png").convert("RGBA")
        self.tex_filigree = Image.open(self.vanilla / "images/packed/inspect_relic_screen/relic_inspect_frame.png").convert("RGBA")
        self.tex_sts2_logo = Image.open(self.vanilla / "images/ui/sts2_logo_static.png").convert("RGBA")
        self.tex_rug = Image.open(self.vanilla / "images/rooms/merchant_room/shop_rug.png").convert("RGBA")

        # Vanilla VFX additive masks
        lg_arr = np.array(Image.open(self.vanilla / "images/vfx/light.png").convert("RGBA"), np.float32) / 255.0
        self.vfx_light = lg_arr[:, :, :3].mean(axis=2) * lg_arr[:, :, 3]
        sp_arr = np.array(Image.open(self.vanilla / "images/vfx/globby_spark.png").convert("RGBA"), np.float32) / 255.0
        self.vfx_spark = sp_arr[:, :, :3].mean(axis=2) * sp_arr[:, :, 3]

        self.particles = VanillaParticleField(self.vanilla / "images/vfx/globby_spark.png", count=52, seed=300)

        self.shakes = [
            (10.50, 14.0, 0.36), (25.79, 6.0, 0.22), (32.88, 7.5, 0.24),
            (42.88, 9.5, 0.28), (46.98, 13.0, 0.34), (53.78, 10.0, 0.30),
            (61.08, 10.5, 0.28), (64.93, 15.0, 0.36), (75.18, 12.0, 0.32),
            (77.53, 8.0, 0.24), (79.88, 7.5, 0.24), (82.23, 15.0, 0.38),
            (89.07, 5.5, 0.16),  # hero potion drop touchdown thud!
            (95.18, 5.5, 0.18), (97.25, 6.0, 0.20), (99.33, 7.0, 0.22),
            (106.26, 13.0, 0.36), (110.93, 12.0, 0.34), (116.21, 5.5, 0.22),
        ]

        print("Building vanilla STS2 UI overlays, card frames & potion physics stage...", flush=True)
        self._build_overlays()
        self._build_potion_stage()
        self._build_act8_assets()
        print("All vanilla-styled overlays cached.", flush=True)

    def _build_overlays(self) -> None:
        self.ov_open1 = build_centered_poetic_roi("在攀登的尽头……", "Beyond the Spire's Summit...", y_center=890, cn_size=44)
        self.ov_open2 = build_centered_poetic_roi("一场跨越云海与铁道的漫长征程", "A Journey Across Clouds and Rails", y_center=890, cn_size=44)

        self.emblem_beast_lg = tint_alpha_image(Image.open(self.repo / "images/map/imagination_beast_boss_icon.png"), 248)
        self.emblem_sunmoon_lg = tint_alpha_image(Image.open(self.repo / "images/map/sun_and_moon_boss_icon.png"), 248)
        self.emblem_beast_sm = tint_alpha_image(Image.open(self.repo / "images/map/imagination_beast_boss_icon.png"), 168)
        self.emblem_sunmoon_sm = tint_alpha_image(Image.open(self.repo / "images/map/sun_and_moon_boss_icon.png"), 168)
        self.sts2_logo_gold = tint_alpha_image(
            self.tex_sts2_logo, 114, top_col=(255, 248, 232), bot_col=COL_GOLD_HI, glow_col=(240, 196, 98), glow_r=10
        )
        self.filigree_big = make_filigree_border(self.tex_filigree, 1480, 790, corner_scale=0.88)
        self.filigree_card_vfx = pil_rgba_to_roi(
            make_filigree_border(self.tex_filigree, 1590, 770, corner_scale=0.72)
        )

        # Act II Title Slam — uses official Slay the Spire II logo + vanilla filigree border + twin gold boss emblems!
        t_im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        fg_arr = np.array(self.filigree_big, np.float32)
        fg_arr[:, :, 3] *= 0.68
        t_im.alpha_composite(Image.fromarray(fg_arr.astype(np.uint8), "RGBA"), ((W - 1480) // 2, (H - 790) // 2))
        t_im.alpha_composite(self.sts2_logo_gold, ((W - self.sts2_logo_gold.width) // 2, 162))
        d = ImageDraw.Draw(t_im)
        draw_brass_rule(d, W // 2, 318, 320, color=COL_VANILLA_GOLD + (215,), diamond=6)
        t_im.alpha_composite(self.emblem_sunmoon_sm, (W // 2 - 585, 368))
        t_im.alpha_composite(self.emblem_beast_sm, (W // 2 + 375, 368))

        t_im = Image.alpha_composite(t_im, make_gold_foil_text_layer(
            (W, H), "尖塔：琐事", get_font(FONT_STS_ZHS_B, 122), W // 2, 444, tracking=16.0, glow_radius=18))
        t_im = Image.alpha_composite(t_im, make_gold_foil_text_layer(
            (W, H), "v3.0.0  ·  征程", get_font(FONT_STS_ZHS_B, 70), W // 2, 600, tracking=12.0, glow_radius=14,
            top_col=(255, 245, 218), mid_col=COL_GOLD_HI, bot_col=COL_VANILLA_GOLD))
        d = ImageDraw.Draw(t_im)
        draw_brass_rule(d, W // 2, 678, 380, color=COL_VANILLA_GOLD + (225,), diamond=7)
        draw_tracked_text(d, W // 2, 704, "THE JOURNEY  —  MAJOR CONTENT UPDATE",
                          get_font(FONT_STS_KREON_B, 25), COL_VANILLA_CREAM + (242,), tracking=6.0, anchor_center=True)
        draw_tracked_text(d, W // 2, 756, "自 v2.0.13 以来最大规模内容更新",
                          get_font(FONT_STS_ZHS_M, 24), COL_SILVER + (232,), tracking=4.5, anchor_center=True)
        self.ov_title_slam = pil_rgba_to_roi(t_im)

        # Act III-A Map right-side panel — built on genuine vanilla STS2 reward_panel.png + reward_banner.png!
        mc = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        px, py, pw, ph = 1106, 152, 742, 796
        rp = self.tex_panel.resize((pw, ph), Image.Resampling.LANCZOS)
        rp_arr = np.array(rp, np.float32)
        rp_arr[:, :, :3] *= 0.56  # rich dark slate tone for high-contrast reading
        rp_arr[:, :, 3] *= 0.94
        mc.alpha_composite(Image.fromarray(np.clip(rp_arr, 0, 255).astype(np.uint8), "RGBA"), (px, py))
        rp_fg = make_filigree_border(self.tex_filigree, pw - 22, ph - 22, corner_scale=0.58)
        mc.alpha_composite(rp_fg, (px + 11, py + 11))
        # Mini vanilla ribbon banner across top of map panel
        mbn = self.tex_banner.resize((520, 96), Image.Resampling.LANCZOS)
        mc.alpha_composite(mbn, (px + (pw - 520) // 2, py - 34))
        d = ImageDraw.Draw(mc)
        draw_tracked_text(d, px + pw // 2, py - 19, "ACT III · 全新第三章",
                          get_font(FONT_STS_ZHS_B, 27), (36, 26, 18, 250), tracking=2.5, anchor_center=True)
        rx = px + 56
        draw_tracked_text(d, px + pw // 2, py + 86, "征  程",
                          get_font(FONT_STS_ZHS_B, 86), COL_VANILLA_GOLD + (255,), tracking=10.0, anchor_center=True)
        draw_tracked_text(d, px + pw // 2, py + 194, "THE JOURNEY",
                          get_font(FONT_STS_KREON_B, 25), COL_VANILLA_CREAM + (235,), tracking=7.5, anchor_center=True)
        draw_brass_rule(d, px + pw // 2, py + 240, 260, color=COL_VANILLA_GOLD + (190,), diamond=5)
        bullets = [
            ("双线九列星盘地图", "拱窗走廊 × 三支线海滨铁道交织并行"),
            ("同层横向铁道跃迁", "独立随机池 · 互不消耗走廊遭遇队列"),
            ("并列双终局 Boss", "进阶 10 解锁双 Boss 跨线桥连续决战"),
            ("31 种可破坏场景陈设", "走廊名画 · 铁道器物 · 5 节武装炮塔车厢"),
            ("双专属 60fps 休息处", "海滨候车站 × 断廊悬空云海台（三态天色）"),
        ]
        by = py + 276
        f_bt = get_font(FONT_STS_ZHS_B, 26)
        f_bd = get_font(FONT_STS_ZHS_M, 20)
        for bt, bd in bullets:
            d.polygon([(rx + 8, by + 13), (rx + 15, by + 20), (rx + 8, by + 27), (rx + 1, by + 20)],
                      fill=COL_VANILLA_GOLD + (255,))
            d.text((rx + 28, by + 2), bt, font=f_bt, fill=COL_GOLD_HI + (255,))
            d.text((rx + 28, by + 37), bd, font=f_bd, fill=COL_SILVER + (238,))
            by += 90
        self.ov_map_card = pil_rgba_to_roi(mc)

        # Lower thirds built on genuine vanilla hover_tip.png NinePatch!
        ht = self.tex_hover
        self.lt_train_intact = build_lower_third_vanilla(ht, "海滨铁道 · 完整车厢与海域奇观", "COASTAL EXPRESS · 21 ENCOUNTERS · 37 DYNAMIC STAGES", "ACT III · 双线场景")
        self.lt_train_ruined = build_lower_third_vanilla(ht, "海滨铁道 · 破损敞开海景视差", "COASTAL EXPRESS · RUINED CARRIAGE · 11 RARE OCEAN WONDERS", "ACT III · 双线场景", COL_CYAN)
        self.lt_sparrows = build_lower_third_vanilla(ht, "彩窗残翼 · 棱镜折射", "STAINED-GLASS SPARROWS · PRISMATIC REFRACTION", "拱窗走廊 · 弱敌")
        self.lt_portrait = build_lower_third_vanilla(ht, "越框肖像画与静物陪框", "UNFRAMED PORTRAIT & STILL-LIFE · CANVAS RETREAT", "拱窗走廊 · 40+30 骨骼")
        self.lt_pocketwatch = build_lower_third_vanilla(ht, "时间扭曲之怀表", "TIMEWARP POCKETWATCH · 24-HOUR CELESTIAL DIAL", "拱窗走廊 · 常规遭遇")
        self.lt_arsonist = build_lower_third_vanilla(ht, "纵火者 · 余烬倒数", "ARSONIST · EMBER COUNTDOWN", "拱窗走廊 · 常规遭遇", COL_AMBER)
        self.lt_eclipse_dev = build_lower_third_vanilla(ht, "衔日食影兽 · 实时五回合日食", "ELITE · ECLIPSE DEVOURER · REAL-TIME SOLAR OCCLUSION", "走廊精英", COL_AMBER)
        self.lt_imps = build_lower_third_vanilla(ht, "错印活字偶 ×2 · 刃盾翻转", "INFINITE LIBRARY · MISPRINT TYPE-IMPS", "无尽书库 · 弱敌")
        self.lt_vakuu = build_lower_third_vanilla(ht, "我（瓦库之余孽）· 反客为主", "ELITE · REMNANT OF VAKUU · PILOT 28 ENEMY COMMAND CARDS", "无尽书库 · 精英", COL_CYAN)
        self.lt_brake = build_lower_third_vanilla(ht, "司闸鬼 · 五档超速急刹", "RAIL ELITE · BRAKE FIEND · LIVE SPEEDOMETER & REDLINE", "铁道精英 · 雪林机车", COL_CYAN)
        self.lt_inspector = build_lower_third_vanilla(ht, "列车检票员与售票员 · 和平购票", "TICKET INSPECTOR & SELLER · PAY 150G OR FIGHT", "海滨铁道 · 常规")
        self.lt_waiter = build_lower_third_vanilla(ht, "餐车侍者 · 9 款双刃料理", "DINING CAR WAITER · 9 COASTAL-EXPRESS DISHES", "海滨铁道 · 常规")
        self.lt_seagull = build_lower_third_vanilla(ht, "茶壶蟹与煤烟海鸥 · 衔牌窃贼", "TEAPOT CRABS & SOOT GULL · SNATCHES LIVE HAND CARD", "海滨铁道 · 常规", COL_CYAN)
        self.lt_furnace = build_lower_third_vanilla(ht, "燃煤胃炉 · 过压爆膛击晕", "RAIL ELITE · COALBELLY FURNACE · PARALLEL ARMED TRAIN", "铁道精英 · 56 骨骼", COL_AMBER)
        self.lt_corsair = build_lower_third_vanilla(ht, "铁帆海盗船 · 双滑索跳帮海战", "RAIL ELITE · IRONCLAD CORSAIR · 7 SPINE RIGS · 281 BONES", "铁道精英 · 5 种登船机兵", COL_GOLD_HI)
        self.lt_reworks = build_lower_third_vanilla(ht, "茂林倒悬三部曲 · 深处多 Boss 重做", "OVERGROWTH HANGING TRIO · GILDED SCARAB · DEPTHS BOSS REWORKS", "旧章扩容与精修")

        # Boss I & Boss II Emblem Cards framed by vanilla relic_inspect_frame.png!
        self.ov_boss1_card = self._make_boss_card_roi(
            self.emblem_beast_lg, "CORRIDOR TERMINAL BOSS · 走廊终局", "想象之兽",
            "BEAST OF IMAGINATION", "八大艺术世界实时径向波重绘  ·  650 / 690 HP", COL_VANILLA_GOLD)
        self.ov_boss2_card = self._make_boss_card_roi(
            self.emblem_sunmoon_lg, "RAILWAY TERMINAL BOSS · 铁道终局", "杰作 #A0002 日 · #A0003 月",
            "MASTERPIECES #A0002 & #A0003", "月落拂晓  ·  烈阳升海  ·  三阶段日全食合朔终战", COL_AMBER, 72)

        # Imagination Beast live top-left 8-world badges (vanilla hover_tip.png NinePatch!)
        self.world_badges = [
            (0,   20,  build_top_badge_vanilla(ht, "01", "星夜之兽", "STARRY NIGHT · VAN GOGH OIL", COL_VANILLA_GOLD)),
            (21,  38,  build_top_badge_vanilla(ht, "02", "水墨之兽", "INK WASH · SONG-YUAN SCROLL", (214, 218, 212))),
            (39,  62,  build_top_badge_vanilla(ht, "03", "拼贴之兽", "COLLAGE · 7FPS PAPER THEATRE", (228, 196, 146))),
            (63,  85,  build_top_badge_vanilla(ht, "04", "立体之兽", "CUBISM · SYNTHETIC ATELIER", (242, 152, 92))),
            (86,  109, build_top_badge_vanilla(ht, "05", "千禧之兽", "FRUTIGER AERO · GLOSSY SEA V6", (98, 224, 240))),
            (110, 129, build_top_badge_vanilla(ht, "06", "极繁之兽", "MAXIMALISM · GILDED WUNDERKAMMER", (244, 184, 88))),
            (130, 199, build_top_badge_vanilla(ht, "07", "字符之兽", "ANSI ASCII · CURVED CRT ABYSS", (92, 232, 216))),
        ]
        self.badge_realism = build_top_badge_vanilla(ht, "08", "现实之兽", "REALISM · 35MM SHUTTER · DISENCHANTED", (206, 222, 236))
        self.lt_beast_worlds = build_lower_third_vanilla(ht, "八大艺术世界 · 实时全场着色器演化", "LIVE RADIAL-WAVE WORLD TRANSFORMATIONS", "BOSS I · 想象之兽")
        self.lt_realism = build_lower_third_vanilla(ht, "压轴形态 · 现实之兽【祛魅】", "BEAST OF REALISM · NEUTRALIZES ALL BUFFS & DEBUFFS", "BOSS I · 光学快门转场", (190, 214, 232))

        self.ov_aff_decon = build_centered_poetic_roi("手牌折磨 · 解构（撕裂为卡面与描述两半）", "AFFLICTION · DECONSTRUCTED", y_center=92, cn_size=36)
        self.ov_aff_ascii = build_centered_poetic_roi("手牌折磨 · 字符化（首位数值 ×2 · 其余 ÷2）", "AFFLICTION · ENCODED — POSITION BITSHIFT", y_center=92, cn_size=36)
        self.ov_aff_melt = build_centered_poetic_roi("手牌折磨 · 燃蚀（透明纸张蚀洞直视日全食）", "AFFLICTION · SMOLDERING — PAPER-BURN SHADER", y_center=92, cn_size=36)

        self.lt_moon = build_lower_third_vanilla(ht, "第一阶段 · 杰作 #A0003 月", "PHASE I · MASTERPIECE #A0003: MOON · TIDAL SURGE", "BOSS II · 200 / 212 HP", (142, 186, 240))
        self.lt_sun = build_lower_third_vanilla(ht, "第二阶段 · 杰作 #A0002 日", "PHASE II · MASTERPIECE #A0002: SUN · SOLAR CORONA", "BOSS II · 300 / 313 HP", COL_VANILLA_GOLD)
        self.lt_solunar = build_lower_third_vanilla(ht, "第三阶段 · 未竟之作 #A???? 明", "PHASE III · UNFINISHED #A????: SOLUNAR · DIAMOND RING", "BOSS II · 400 / 414 HP", COL_AMBER)

        # Official vanilla reward_banner.png headers for Act VIII!
        self.ov_potions_hdr = make_reward_banner_header(self.tex_banner, "38 瓶全新药水", "25 POOL + 13 EVENT POTIONS  ·  29 UNIQUE GOUACHE ARTWORKS", 860, 126, 14)
        self.ov_relics_hdr = make_reward_banner_header(self.tex_banner, "23 件全新事件遗物", "23 NEW EVENT RELICS  ·  15 EXISTING ICONS RESTYLED", 880, 128, 22)
        self.ov_cards_hdr = make_reward_banner_header(self.tex_banner, "+52 张全新卡牌 · 4 附魔", "63 TOTAL CARDS  ·  5 QUESTS  ·  9 DISHES  ·  28 VAKUU COMMANDS", 960, 128, 20)
        self.ov_sys_hdr = make_reward_banner_header(self.tex_banner, "系统重塑 · 极限优化", "VISUAL SETTINGS  ·  INTENT GRAPH  ·  DUAL-VERSION  ·  MOBILE", 920, 128, 20)
        self.lt_events_flash = build_lower_third_vanilla(ht, "81 个奇遇事件（+43 全新）", "81 EVENTS · +43 NEW · 38 REWRITTEN · 100% LIVE ARTWORK", "EVENTS · 极速巡礼", COL_VANILLA_GOLD)

        self.ov_death_beast = build_centered_poetic_roi("大梦初醒 · 八态渐快倒叙交响", "AWAKENING FROM THE GRAND DREAM", y_center=932, cn_size=44)
        self.ov_death_sm = build_centered_poetic_roi("日月解缚 · 破晓归途", "SOLUNAR UNBOUND · DAWN AFTERMATH", y_center=932, cn_size=44)

        # End Card (113.90 -> 120.00s) — official Slay the Spire II logo + vanilla filigree + hover_tip stat pill!
        ec = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        ec.alpha_composite(Image.fromarray(fg_arr.astype(np.uint8), "RGBA"), ((W - 1480) // 2, (H - 790) // 2))
        logo_sm = tint_alpha_image(self.tex_sts2_logo, 92, top_col=(255, 248, 232), bot_col=COL_GOLD_HI, glow_r=8)
        ec.alpha_composite(self.emblem_sunmoon_sm, (W // 2 - 470, 204))
        ec.alpha_composite(logo_sm, ((W - logo_sm.width) // 2, 238))
        ec.alpha_composite(self.emblem_beast_sm, (W // 2 + 260, 204))
        d = ImageDraw.Draw(ec)
        draw_brass_rule(d, W // 2, 404, 340, color=COL_VANILLA_GOLD + (215,), diamond=6)
        ec = Image.alpha_composite(ec, make_gold_foil_text_layer(
            (W, H), "尖塔：琐事", get_font(FONT_STS_ZHS_B, 108), W // 2, 488, tracking=16.0, glow_radius=18))
        ec = Image.alpha_composite(ec, make_gold_foil_text_layer(
            (W, H), "v3.0.0  ·  征程  THE JOURNEY", get_font(FONT_STS_ZHS_B, 42), W // 2, 608, tracking=8.0, glow_radius=10,
            top_col=(255, 244, 214), mid_col=COL_GOLD_HI, bot_col=COL_VANILLA_GOLD))
        d = ImageDraw.Draw(ec)
        draw_brass_rule(d, W // 2, 668, 410, color=COL_VANILLA_GOLD + (195,), diamond=5)
        self.ov_end_base = pil_rgba_to_roi(ec)

        es = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        stat_box = make_vanilla_hover_tip_box(self.tex_hover, 1180, 68, border_scale=0.52, opacity=0.92)
        es.alpha_composite(stat_box, ((W - stat_box.width) // 2, 742))
        d = ImageDraw.Draw(es)
        draw_tracked_text(d, W // 2, 700, "v0.111.1  &  v0.114.0  双版本统一包  ·  零前置依赖",
                          get_font(FONT_STS_ZHS_B, 24), COL_VANILLA_CREAM + (248,), tracking=3.0, anchor_center=True)
        stats_line = "2 章节   ·   10 Boss   ·   58 遭遇   ·   81 事件   ·   63 卡牌   ·   38 药水   ·   38 遗物   ·   70 Spine 骨骼"
        draw_tracked_text(d, W // 2, 777, stats_line, get_font(FONT_STS_ZHS_M, 21),
                          COL_VANILLA_GOLD + (248,), tracking=1.4, anchor_center=True)
        draw_tracked_text(d, W // 2, 854, "STS2_THINGS  ·  感谢同行，欢迎踏上征程",
                          get_font(FONT_STS_ZHS_B, 24), COL_SILVER + (232,), tracking=5.0, anchor_center=True)
        self.ov_end_stinger = pil_rgba_to_roi(es)

    def _make_boss_card_roi(self, emblem: Image.Image, kicker: str, cn: str, en: str,
                            sub: str, accent: tuple, title_size: int = 102) -> tuple:
        im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        fg = make_filigree_border(self.tex_filigree, 1340, 740, corner_scale=0.80)
        fga = np.array(fg, np.float32); fga[:, :, 3] *= 0.62
        im.alpha_composite(Image.fromarray(fga.astype(np.uint8), "RGBA"), ((W - 1340) // 2, (H - 740) // 2))
        ey = 190
        im.alpha_composite(emblem, ((W - emblem.width) // 2, ey))
        d = ImageDraw.Draw(im)
        draw_tracked_text(d, W // 2, ey + emblem.height + 8, kicker,
                          get_font(FONT_STS_ZHS_B, 22), accent + (242,), tracking=4.5, anchor_center=True)
        draw_brass_rule(d, W // 2, ey + emblem.height + 52, 300, color=accent + (215,), diamond=6)
        im = Image.alpha_composite(im, make_gold_foil_text_layer(
            (W, H), cn, get_font(FONT_STS_ZHS_B, title_size), W // 2, ey + emblem.height + 134,
            tracking=9.0, glow_radius=16, top_col=(255, 244, 212), mid_col=accent, bot_col=COL_GOLD_LO))
        d = ImageDraw.Draw(im)
        draw_tracked_text(d, W // 2, ey + emblem.height + 218, en,
                          get_font(FONT_STS_KREON_B, 25), COL_VANILLA_CREAM + (238,), tracking=7.0, anchor_center=True)
        draw_tracked_text(d, W // 2, ey + emblem.height + 266, sub,
                          get_font(FONT_STS_ZHS_M, 23), COL_SILVER + (232,), tracking=2.6, anchor_center=True)
        return pil_rgba_to_roi(im)

    def _build_potion_stage(self) -> None:
        """
        Dedicated Potion Drop-Bounce-Wave-Grid Stage (88.73 -> 95.18s):
        Warm-lit stone ground overlaid with the genuine vanilla STS2 merchant shop_rug.png in subtle perspective!
        """
        # Start from warm corridor stone interior, darken upper wall & spotlight center floor
        cor = self.seq.get_still("images/rooms/journey_corridor/journey_corridor_01_interior.png")
        bg = cv2.resize(cor, (W, H), interpolation=cv2.INTER_AREA).astype(np.float32) * 0.42
        bg = cv2.GaussianBlur(bg, (0, 0), 7.0)
        # Ground plane warmth & perspective-warped genuine vanilla shop_rug.png across floor y=240..840
        rug_arr = np.array(self.tex_rug.convert("RGBA"), dtype=np.uint8)
        rh, rw = rug_arr.shape[:2]
        src_pts = np.array([[0, 0], [rw, 0], [rw, rh], [0, rh]], dtype=np.float32)
        dst_pts = np.array([[220, 210], [1700, 210], [1835, 795], [85, 795]], dtype=np.float32)
        H_mat = cv2.getPerspectiveTransform(src_pts, dst_pts)
        warped = cv2.warpPerspective(rug_arr, H_mat, (W, H), flags=cv2.INTER_LANCZOS4,
                                     borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
        wa = (warped[:, :, 3:4].astype(np.float32) / 255.0) * 0.62
        w_rgb = warped[:, :, :3].astype(np.float32) * 0.52  # deep moody emerald rug so bright potions POP!
        bg = bg * (1.0 - wa) + w_rgb * wa

        # Warm overhead pool-of-light radial spotlight right in the center of the rug
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        spot = np.exp(-(((xx - W * 0.5) / 680.0) ** 2 + ((yy - 485.0) / 310.0) ** 2))
        bg += np.array([48.0, 38.0, 22.0], np.float32)[None, None, :] * spot[:, :, None]
        # Subtle darker bottom bay for the native STS2 hover_tip.png tooltip panel
        bot_fade = np.clip((yy - 730.0) / 140.0, 0.0, 1.0)[:, :, None]
        bg *= (1.0 - 0.52 * bot_fade)
        self.potion_stage_bg = np.clip(bg, 0, 255).astype(np.uint8)

        # Load all 29 UNIQUE SHA-256 live mod potions (zero duplicates!)
        pdir = self.repo / "images/potions/large"
        seen: dict[str, Path] = {}
        for p in sorted(pdir.glob("*.png")):
            h = hashlib.sha256(p.read_bytes()).hexdigest()
            seen.setdefault(h, p)
        paths = list(seen.values())
        # Place our 3 spotlight potions at prominent symmetric grid slots!
        by_name = {p.name: p for p in paths}
        featured = [s[0] for s in POTION_SPOTLIGHTS]
        others = [p for p in paths if p.name not in featured]
        ordered = list(others)
        # Grid is 3 rows: row 0 = 10 cols (idx 0..9), row 1 = 10 cols (idx 10..19), row 2 = 9 cols (idx 20..28)
        # Slot 14 (row 1 center-left) = Merchant's Rebate, Slot 15 = Tetra-Core Plasma, Slot 4 = Prism Phial
        ordered.insert(4, by_name[featured[2]])
        ordered.insert(14, by_name[featured[0]])
        ordered.insert(15, by_name[featured[1]])

        self.potion_items = []
        row_counts = [10, 10, 9]
        row_ys = [368.0, 540.0, 708.0]  # floor anchor y of each row
        col_gap = 152.0
        idx = 0
        for r, cnt in enumerate(row_counts):
            x_start = W * 0.5 - (cnt - 1) * col_gap * 0.5
            for c in range(cnt):
                p = ordered[idx]
                rgba = np.array(Image.open(p).convert("RGBA"), dtype=np.uint8)
                cx = x_start + c * col_gap
                fy = row_ys[r]
                # Radial sinusoidal WAVE drop delay radiating smoothly outward from center (col ~4.5, row 1)!
                dist_c = abs(c - (cnt - 1) * 0.5)
                wave_delay = 1.08 + dist_c * 0.145 + abs(r - 1) * 0.16 + math.sin(c * 0.9 + r * 1.4) * 0.04
                tilt0 = (c - (cnt - 1) * 0.5) * 2.4 * (-1 if r % 2 else 1)
                self.potion_items.append({
                    "name": p.name, "rgba": rgba, "row": r, "col": c,
                    "cx": cx, "fy": fy, "delay": wave_delay, "tilt": tilt0,
                    "is_hero": p.name == featured[0],
                })
                idx += 1

        self.potion_index_by_name = {it["name"]: i for i, it in enumerate(self.potion_items)}
        self.potion_sel_frame = np.array(
            self.tex_filigree.resize((164, 164), Image.Resampling.LANCZOS), dtype=np.uint8
        )

        # Pre-render the 3 EXACT VANILLA STS2 hover_tip.png effect boxes for bottom center (y = 776..1016)!
        self.potion_tip_rois = []
        bw, bh = 1140, 206
        for fn, title_cn, meta, rcol, desc_markup, counter_txt in POTION_SPOTLIGHTS:
            box = make_vanilla_hover_tip_box(self.tex_hover, bw, bh, border_scale=0.92, opacity=0.96)
            # Subtle warm golden top accent line inside bevel
            d = ImageDraw.Draw(box)
            # Miniature preview bottle inside ornate vanilla corner frame on left side of tooltip box!
            ic_x, ic_y = 44, 42
            fr_sm = self.tex_filigree.resize((144, 144), Image.Resampling.LANCZOS)
            d.rounded_rectangle([ic_x + 8, ic_y + 8, ic_x + 136, ic_y + 136], radius=12,
                                fill=(16, 22, 30, 220))
            pic = Image.open(pdir / fn).convert("RGBA").resize((118, 118), Image.Resampling.LANCZOS)
            box.alpha_composite(pic, (ic_x + 13, ic_y + 13))
            box.alpha_composite(fr_sm, (ic_x, ic_y))

            d = ImageDraw.Draw(box)
            tx = 218
            f_title = get_font(FONT_STS_ZHS_B, 36)
            f_meta = get_font(FONT_STS_ZHS_M, 19)
            f_desc = get_font(FONT_STS_ZHS_M, 26)
            f_cnt = get_font(FONT_STS_KREON_R, 18)
            # Exact hover_tip.tscn Title color: #EFC851 with (3,2) shadow!
            d.text((tx + 3, 42 + 2), title_cn, font=f_title, fill=(0, 0, 0, 175))
            d.text((tx, 42), title_cn, font=f_title, fill=COL_VANILLA_GOLD + (255,))
            tw_t = d.textlength(title_cn, font=f_title)
            d.text((tx + tw_t + 20, 56), meta, font=f_meta, fill=rcol + (242,))
            d.line([(tx, 94), (bw - 24, 94)], fill=(120, 152, 168, 145), width=2)
            # Rich [gold] & [blue] exact localization text!
            draw_rich_sts_text(d, tx, 108, bw - tx - 30, desc_markup, f_desc, line_h=38, shadow=True)
            # Bottom-right crisp counter label
            cw_c = d.textlength(counter_txt, font=get_font(FONT_STS_ZHS_M, 16))
            d.text((bw - cw_c - 22, bh - 18), counter_txt, font=get_font(FONT_STS_ZHS_M, 16),
                   fill=(178, 196, 210, 215))
            rx, ry, rgb, af = pil_rgba_to_roi(box)
            self.potion_tip_rois.append((rx + (W - box.width) // 2, ry + 780, rgb, af))

    def _build_act8_assets(self) -> None:
        # Full vertical Act 3 dual-route map scroll
        m_rgb = cv2.cvtColor(cv2.imread(str(self.repo / "build/journey-map-verify/preview/journey_map_full_scroll.png")), cv2.COLOR_BGR2RGB)
        gm = m_rgb.mean(axis=2)
        cols = np.where(gm.max(axis=0) > 18)[0]
        rows = np.where(gm.max(axis=1) > 18)[0]
        mc = m_rgb[rows[0] : rows[-1] + 1, cols[0] : cols[-1] + 1]
        tw = 960
        self.map_scroll = cv2.resize(mc, (tw, int(round(mc.shape[0] * (tw / mc.shape[1])))), interpolation=cv2.INTER_LANCZOS4)

        self.bg_starry_dark = make_framed_stage_backdrop(self.seq.get_still("images/rooms/imagination_beast/van_gogh_starry_panorama.png"), 18, 0.34)
        self.bg_corridor_dark = make_framed_stage_backdrop(self.seq.get_still("images/rooms/journey_corridor/journey_corridor_01_interior.png"), 18, 0.25)
        self.bg_eclipse_dark = make_framed_stage_backdrop(self.seq.get_still("docs/previews/sun_and_moon_phase3/eclipse_03_diamond_ring.png"), 20, 0.38)
        self.bg_ascii_dark = make_framed_stage_backdrop(self.seq.get_still("images/rooms/imagination_beast/ascii_sky_panorama.png"), 12, 0.42)
        self.bg_moon_dark = make_framed_stage_backdrop(self.seq.get_still("images/rooms/sun_and_moon/moon_surface_equirect.png"), 22, 0.24)

        # 23 brand-new live relics framed with vanilla relic_inspect_frame.png accents!
        rdir = self.repo / "images/relics"
        rpaths = [rdir / fn for fn in NEW_23_RELICS if (rdir / fn).is_file()]
        hi_relics = {"things_gilded_pass.png", "things_star_rail_timetable.png",
                     "things_clockwork_finch_overclocked.png", "things_solar_mark.png", "things_lunar_mark.png"}
        self.relic_strips = [
            make_relic_strip(rpaths[:12], 196, 72, self.tex_filigree, hi_relics),
            make_relic_strip(rpaths[12:], 196, 72, self.tex_filigree, hi_relics),
        ]
        # Bottom vanilla hover_tip caption for Relics
        self.ov_relics_tip = build_lower_third_vanilla(
            self.tex_hover, "金边通票 · 星轨时刻表 · 超频机械雀 · 日月印记",
            "PLUS 3 NEW REST SITE ACTIONS: FORGE STAR · WIND UP · OVERCLOCK", "23 NEW EVENT RELICS"
        )

        # 12 FULL GENUINE VANILLA-FRAMED STS2 CARDS (using ui_atlas_0/1.png!)
        cb = VanillaCardBuilder(self.vanilla)
        card_tiles = [
            cb.build_card(self.repo / "images/packed/card_portraits" / rel,
                          t_cn, ty_cn, desc, ct, pool, rar, cost, out_h=560)
            for rel, t_cn, ty_cn, desc, ct, pool, rar, cost in VANILLA_SHOWCASE_CARDS
        ]
        th_c, tw_c = card_tiles[0].shape[:2]
        gap_c = 38
        step_c = tw_c + gap_c
        sw_c = len(card_tiles) * step_c
        strip_c = np.zeros((th_c, sw_c * 2, 4), dtype=np.uint8)
        for i, ct_arr in enumerate(card_tiles):
            x = i * step_c + gap_c // 2
            strip_c[:, x : x + tw_c] = ct_arr
            strip_c[:, sw_c + x : sw_c + x + tw_c] = ct_arr
        self.vanilla_cards_strip = strip_c
        self.ov_cards_tip = build_lower_third_vanilla(
            self.tex_hover, "销毁证据 · 白昼/长夜 · 12 变体手订残卷 · 5 任务牌 · 28 瓦库指令牌",
            "4 NEW ENCHANTMENTS: LEAD-CLIPPED · SLEEVED · FROZEN · SUNSCORCHED", "原版卡牌框实装"
        )

        # 16 PURE FULL-BLEED LIVE EVENT ARTWORKS (3440x1616 cropped tightly onto painted diorama!)
        self.event_flash_frames: list[np.ndarray] = []
        for fn in LIVE_EVENT_FLASH_FILES:
            src = Image.open(self.repo / "images/events" / fn).convert("RGB")
            # Live STS2 3440x1616 event art places the richly lit diorama around x=28%..35% (left of UI).
            # Zoom 1.32x and center squarely on the lit diorama (~x=31%) so the illustration fills 100% boldly!
            sc = (H * 1.32) / src.height
            rs = src.resize((int(round(src.width * sc)), int(round(src.height * sc))), Image.Resampling.LANCZOS)
            cx_d = int(rs.width * 0.305)
            x0 = max(0, min(rs.width - W, cx_d - W // 2))
            y0 = max(0, (rs.height - H) // 2)
            crop = rs.crop((x0, y0, x0 + W, y0 + H))
            self.event_flash_frames.append(np.array(crop, dtype=np.uint8))

        # Systems KPI Tiles rendered on GENUINE VANILLA hover_tip.png NinePatch panels!
        kpis = [
            ("380", "项原生可视化配置", "379 项联机同步 v3 + 本地移动端触控模式", COL_VANILLA_GOLD),
            ("89 / 89", "Intent Graph 适配", "299 条声明式规则 · 358/358 双语词条", COL_VANILLA_BLUE),
            ("511 / 521", "双版本统一 4 文件包", "v0.111.1 & v0.114.0（+10 恐域）零前置", COL_GOLD_HI),
            ("219 ms", "D3D12 着色器编译", "走廊首次编译由 >60s 卡顿降至 219–379ms", (126, 224, 152)),
            ("-500 MiB", "Android 移动端减负", "Adreno 专属精简着色器行数 -82.3%", COL_VANILLA_BLUE),
            ("F2", "暂停栏一键问题反馈", "420 招式名原版润色 · 5 款小游戏触控升级", COL_AMBER),
        ]
        self.sys_tile_rois = []
        tw, th = 548, 190
        gx0 = (W - (tw * 3 + 38 * 2)) // 2
        gy0 = 236
        for idx, (num, title, desc, acc) in enumerate(kpis):
            box = make_vanilla_hover_tip_box(self.tex_hover, tw, th, border_scale=0.82, opacity=0.95)
            d = ImageDraw.Draw(box)
            d.rectangle([30, 38, 36, th - 6], fill=acc + (245,))
            d.text((54, 34), num, font=get_font(FONT_STS_KREON_B, 56), fill=(0, 0, 0, 180))
            d.text((52, 32), num, font=get_font(FONT_STS_KREON_B, 56), fill=acc + (255,))
            d.text((54, 108), title, font=get_font(FONT_STS_ZHS_B, 28), fill=(0, 0, 0, 180))
            d.text((52, 106), title, font=get_font(FONT_STS_ZHS_B, 28), fill=COL_VANILLA_CREAM + (255,))
            d.text((52, 148), desc, font=get_font(FONT_STS_ZHS_M, 19), fill=COL_SILVER + (238,))
            rx, ry, rgb, af = pil_rgba_to_roi(box)
            ci, ri = idx % 3, idx // 3
            self.sys_tile_rois.append((rx + gx0 + ci * (tw + 38) - 16, ry + gy0 + ri * (th + 26) - 16, rgb, af))

        # 6 regional Gold Crossroad Lock Stamps inside vanilla hover_tip bar
        lock_names = [
            ("overgrowth", "茂林"), ("underdocks", "暗港"), ("hive", "虫巢"),
            ("things_depths", "深处"), ("glory", "荣光"), ("things_journey", "征程"),
        ]
        ldir = self.repo / "images/packed/map/crossroad_locks"
        lbox = make_vanilla_hover_tip_box(self.tex_hover, 1220, 166, border_scale=0.75, opacity=0.93)
        d = ImageDraw.Draw(lbox)
        f_lk = get_font(FONT_STS_ZHS_B, 19)
        for i, (reg, lbl) in enumerate(lock_names):
            cx = 132 + i * 196
            lp = ldir / f"crossroad_lock_{reg}_locked.png"
            if not lp.is_file():
                ms = [m for m in sorted(ldir.glob(f"*{reg}*locked*.png")) if "outline" not in m.name and "unlocked" not in m.name]
                lp = ms[0] if ms else None
            d.ellipse([cx - 48, 32, cx + 48, 128], fill=(214, 198, 166, 242),
                      outline=COL_VANILLA_GOLD + (235,), width=2)
            if lp and lp.is_file():
                ic = Image.open(lp).convert("RGBA").resize((80, 80), Image.Resampling.LANCZOS)
                lbox.alpha_composite(ic, (cx - 40, 40))
            draw_tracked_text(d, cx, 136, f"{lbl}锁印", f_lk, COL_VANILLA_GOLD + (245,), tracking=1.0, anchor_center=True)
        rx, ry, rgb, af = pil_rgba_to_roi(lbox)
        self.ov_locks_strip = (rx + (W - lbox.width) // 2, ry + 720, rgb, af)

    def _blit_lower_third_anim(self, frame: np.ndarray, roi: tuple, tl: float, seg_dur: float) -> None:
        fin = ease_out_cubic(tl / 0.28)
        fout = clamp01((seg_dur - tl) / 0.22)
        blit_roi(frame, roi, dx=int(round((1.0 - fin) * -26.0)), alpha=min(fin, fout))

    def _seq_clip(self, rel_dir: str, prefix: str, f0: int, f1: int, u: float,
                  z0: float = 1.02, z1: float = 1.08, px0: float = 0.0, px1: float = 0.0,
                  py0: float = 0.0, py1: float = 0.0, sx: float = 0.0, sy: float = 0.0,
                  zp: float = 0.0, sharpen: float = 0.22) -> np.ndarray:
        idx = int(round(f0 + clamp01(u) * (f1 - f0)))
        raw = self.seq.get_seq_frame(rel_dir, prefix, idx, to_1080=True, sharpen=sharpen)
        return ken_burns(raw, z0 + (z1 - z0) * u + zp, px0 + (px1 - px0) * u, py0 + (py1 - py0) * u, sx, sy)

    def _cross_rail_wipe(self, a: np.ndarray, b: np.ndarray, p: float) -> np.ndarray:
        p = ease_in_out_cubic(p)
        cut = int(round(p * W))
        out = a.copy()
        if cut > 0:
            out[:, :cut] = b[:, :cut]
        bw = 42
        x0, x1 = max(0, cut - bw), min(W, cut + bw)
        if x1 > x0:
            dist = np.abs(np.arange(x0, x1, dtype=np.float32) - cut) / bw
            g = np.exp(-dist * dist * 4.5)[None, :, None]
            out[:, x0:x1] = np.clip(
                out[:, x0:x1].astype(np.float32) + np.array([255.0, 224.0, 152.0], np.float32) * g * 0.78, 0, 255
            ).astype(np.uint8)
        return out

    def _render_potion_showcase(self, tl: float, t: float, sx: float, sy: float) -> np.ndarray:
        """
        Dedicated 6.45s Potion Drop-Bounce-Wave-Grid Showcase (88.73 -> 95.18s):
          - 0.00..1.08s: Hero potion (商契半价酿) drops dead-center onto vanilla merchant rug floor,
                         squashes & bounces with golden vanilla spark burst + contact shadow!
          - 1.08..2.65s: Hero glides into its aligned slot while all 28 other unique mod potions cascade
                         down in a sweeping radial wave with gravity + squash-bounce + touchdown sparks!
          - 2.65..6.45s: Clean 3-row multi-column grid (10+10+9 = 29 unique artworks) with golden
                         vanilla relic_inspect_frame spotlight stepping across 3 featured potions.
          - 0.40..6.45s: Bottom native STS2 hover_tip.png NinePatch frame displays exact [gold]/[blue] effects!
        """
        frame = ken_burns(self.potion_stage_bg, 1.01 + 0.02 * (tl / 6.45), 0, 0, sx * 0.5, sy * 0.5)
        self.particles.draw(frame, t, intensity=0.42)

        # Determine active spotlight index (0: 0..3.40s, 1: 3.40..4.92s, 2: 4.92..6.45s)
        if tl < 3.40:
            spot_i, spot_tl = 0, max(0.0, tl - 0.36)
        elif tl < 4.92:
            spot_i, spot_tl = 1, tl - 3.40
        else:
            spot_i, spot_tl = 2, tl - 4.92
        spot_name = POTION_SPOTLIGHTS[spot_i][0]

        hero_item = self.potion_items[self.potion_index_by_name[POTION_SPOTLIGHTS[0][0]]]
        grid_mode_p = ease_in_out_cubic((tl - 1.02) / 0.52)  # hero glides smoothly into its multi-col slot!

        # 1) Wave-cascade 28 other potions (draw row 0 -> row 1 -> row 2 for natural painter depth!)
        for it in self.potion_items:
            if it["is_hero"]:
                continue
            dt = tl - it["delay"]
            if dt < -0.02:
                continue
            y_off, bsx, bsy, flash = drop_bounce_physics(dt, fall_dur=0.28, drop_h=660.0,
                                                         b1_dur=0.19, b1_h=46.0, b2_dur=0.11, b2_h=12.0)
            # Tilt unwinds smoothly on landing
            tilt = it["tilt"] * max(0.0, 1.0 - clamp01(dt / 0.34))
            is_active = (tl >= 2.55 and it["name"] == spot_name)
            sz = 134.0
            bob = 0.0
            if is_active:
                pop = ease_out_cubic(spot_tl / 0.22)
                sz = 134.0 * (1.0 + 0.24 * pop)
                bob = -6.0 * math.sin(spot_tl * 4.2) * pop
                # Vanilla light.png radial halo + ornate relic_inspect_frame selector!
                blit_additive_sprite(frame, self.vfx_light, int(it["cx"]), int(it["fy"] - sz * 0.44 + bob),
                                     220, (255.0, 218.0, 118.0), 0.55 * pop)
                blit_rgba_arr(frame, self.potion_sel_frame,
                              int(it["cx"] - 82), int(it["fy"] - sz * 0.46 - 78 + bob), alpha=0.92 * pop)
            blit_potion_transformed(frame, it["rgba"], it["cx"], it["fy"], sz, bsx, bsy,
                                    angle_deg=tilt, shadow_alpha=0.56, y_above=y_off + bob)
            # Vanilla globby_spark burst on touchdown!
            if flash > 0.04:
                blit_additive_sprite(frame, self.vfx_spark, int(it["cx"] - 28 * (1 - flash)),
                                     int(it["fy"] - 8), int(38 * flash + 12), (255.0, 232.0, 152.0), flash * 0.75)
                blit_additive_sprite(frame, self.vfx_spark, int(it["cx"] + 28 * (1 - flash)),
                                     int(it["fy"] - 8), int(38 * flash + 12), (255.0, 232.0, 152.0), flash * 0.75)

        # 2) Hero single bottle (商契半价酿) drops center (960, 620) @ size 248px -> glides into slot (14)!
        hy_off, hsx, hsy, hflash = drop_bounce_physics(tl, fall_dur=0.34, drop_h=720.0,
                                                       b1_dur=0.25, b1_h=86.0, b2_dur=0.14, b2_h=22.0)
        h_cx = (W * 0.5) * (1.0 - grid_mode_p) + hero_item["cx"] * grid_mode_p
        h_fy = 626.0 * (1.0 - grid_mode_p) + hero_item["fy"] * grid_mode_p
        is_hero_active = (spot_i == 0)
        hero_target_sz = 164.0 if is_hero_active else 134.0
        h_sz = 252.0 * (1.0 - grid_mode_p) + hero_target_sz * grid_mode_p
        hbob = (-6.0 * math.sin(max(0.0, tl - 1.5) * 4.2)) if (is_hero_active and tl > 1.5) else 0.0

        # Radiant floor ring + vanilla light.png halo behind hero drop
        if tl >= 0.30:
            ring_dt = tl - 0.34
            if 0.0 <= ring_dt < 0.55:
                rp = ease_out_cubic(ring_dt / 0.55)
                rx, ry = int(42 + 235 * rp), int(14 + 62 * rp)
                ra = (1.0 - rp) ** 1.4
                ov = frame.copy()
                cv2.ellipse(ov, (W // 2, 626), (rx, ry), 0, 0, 360, COL_GOLD_HI, 3, cv2.LINE_AA)
                cv2.addWeighted(ov, ra * 0.78, frame, 1.0 - ra * 0.78, 0, frame)
                # 8 radial vanilla globby_spark dust motes bursting outward on floor impact!
                for k in range(8):
                    ang = k * (math.tau / 8.0) + 0.25
                    px = int(W * 0.5 + math.cos(ang) * (34 + 190 * rp))
                    py = int(622 + math.sin(ang) * (12 + 44 * rp) - 24 * math.sin(rp * math.pi))
                    blit_additive_sprite(frame, self.vfx_spark, px, py, int(44 * (1 - rp) + 12),
                                         (255.0, 232.0, 152.0), ra * 0.90)
            if is_hero_active:
                glow_sz = int(380 * (1.0 - grid_mode_p) + 230 * grid_mode_p)
                blit_additive_sprite(frame, self.vfx_light, int(h_cx), int(h_fy - h_sz * 0.46 + hbob),
                                     glow_sz, (255.0, 218.0, 118.0), 0.56)
                if grid_mode_p > 0.65:
                    fa_sel = clamp01((grid_mode_p - 0.65) / 0.35)
                    blit_rgba_arr(frame, self.potion_sel_frame,
                                  int(h_cx - 82), int(h_fy - h_sz * 0.46 - 78 + hbob), alpha=0.92 * fa_sel)

        blit_potion_transformed(frame, hero_item["rgba"], h_cx, h_fy, h_sz, hsx, hsy,
                                angle_deg=math.sin(tl * 16.0) * 5.0 if (0.34 < tl < 0.72) else 0.0,
                                shadow_alpha=0.64, y_above=hy_off + hbob)

        # 3) Top official vanilla reward_banner.png ribbon
        hdr_a = min(ease_out_cubic(tl / 0.30), smoothstep((6.45 - tl) / 0.22))
        blit_roi(frame, self.ov_potions_hdr, dy=int((1.0 - ease_out_cubic(tl / 0.30)) * -18), alpha=hdr_a)

        # 4) Bottom official vanilla STS2 hover_tip.png effect frame (appears right after hero bounce!)
        if tl >= 0.36:
            tip_in = ease_out_cubic(spot_tl / 0.20)
            tip_out = smoothstep((6.45 - tl) / 0.22)
            blit_roi(frame, self.potion_tip_rois[spot_i], dy=int((1.0 - tip_in) * 22), alpha=min(tip_in, tip_out))
        return self._finish(frame, t, vig=0.30)

    def render_frame(self, fi: int) -> np.ndarray:
        t = fi / FPS
        sx, sy, zp = impact_shake(t, self.shakes)

        # ACT I — COLD OPEN: NATIVE 1080p60 REST SITES (0.00 -> 10.50s)
        if t < 5.25:
            u = t / 5.25
            vf = self.seq.get_video_frame("build/journey-rest-site/journey_corridor_rest_site_clouds_ambient_1080p60.mp4", 600 + fi)
            frame = ken_burns(vf, 1.00 + 0.055 * smoothstep(u), pan_y=-12 * u)
            self.particles.draw(frame, t, intensity=0.45)
            ta = min(smoothstep((t - 0.9) / 0.9), smoothstep((4.85 - t) / 0.65))
            blit_roi(frame, self.ov_open1, dy=int((1.0 - smoothstep((t - 0.9) / 0.9)) * 16), alpha=ta)
            if t < 1.25:
                frame = (frame.astype(np.float32) * smootherstep(t / 1.25)).astype(np.uint8)
            return self._finish(frame, t, vig=0.30)

        if t < 10.50:
            tl = t - 5.25
            u = tl / 5.25
            v2 = self.seq.get_video_frame("build/journey-rest-site/journey_rest_site_coastal_ambient_1080p60_v2.mp4", 480 + int(round(tl * FPS)))
            frame = ken_burns(v2, 1.01 + 0.05 * u + 0.06 * smoothstep((tl - 3.6) / 1.65), pan_y=-10 * u)
            if tl < 0.75:
                v1 = ken_burns(self.seq.get_video_frame("build/journey-rest-site/journey_corridor_rest_site_clouds_ambient_1080p60.mp4", 600 + fi), 1.055, pan_y=-12)
                a = smoothstep(tl / 0.75)
                frame = cv2.addWeighted(v1, 1.0 - a, frame, a, 0)
            self.particles.draw(frame, t, intensity=0.52 + 0.4 * smoothstep((tl - 3.2) / 1.8))
            ta = min(smoothstep((tl - 0.55) / 0.75), smoothstep((4.25 - tl) / 0.55))
            blit_roi(frame, self.ov_open2, dy=int((1.0 - smoothstep((tl - 0.55) / 0.75)) * 14), alpha=ta)
            if tl > 4.55:
                frame = (frame.astype(np.float32) * (1.0 - 0.88 * smoothstep((tl - 4.55) / 0.60))).astype(np.uint8)
            return self._finish(frame, t, vig=0.34 + 0.25 * smoothstep((tl - 3.5) / 1.7))

        # ACT II — MONUMENTAL TITLE SLAM (10.50 -> 15.20s)
        if t < 15.20:
            tl = t - 10.50
            u = tl / 4.70
            frame = ken_burns(self.bg_eclipse_dark, 1.12 - 0.08 * ease_out_cubic(u) + zp, 0, -18 * u, sx, sy)
            frame = cv2.addWeighted(frame, 0.72, ken_burns(self.bg_starry_dark, 1.06 + 0.04 * u, 24 * u, 0), 0.34, 0)
            self.particles.draw(frame, t, intensity=0.92)
            blit_roi(frame, self.ov_title_slam, dx=int(sx * 0.4), dy=int(sy * 0.4),
                     alpha=min(ease_out_quart(tl / 0.35), smoothstep((4.70 - tl) / 0.42)))
            if tl < 0.55:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.55) ** 2.2 * 0.90, cy_frac=0.45)
            return self._finish(frame, t, vig=0.42)

        # ACT III-A — ACT 3 DUAL-ROUTE MAP SCROLL + VANILLA REWARD PANEL (15.20 -> 21.09s)
        if t < 21.09:
            tl = t - 15.20
            u = tl / 5.89
            frame = ken_burns(self.bg_corridor_dark, 1.04 + 0.04 * u, -25 * u, 0)
            mh, mw = self.map_scroll.shape[:2]
            max_y = max(0, mh - H + 80)
            y_src = int(round((1.0 - ease_in_out_cubic(min(1.0, u * 1.04))) * max_y))
            view = self.map_scroll[max(0, y_src - 40) : max(0, y_src - 40) + H]
            if view.shape[0] < H:
                view = np.pad(view, ((0, H - view.shape[0]), (0, 0), (0, 0)), mode="edge")
            mx0 = 84
            frame[:, mx0 - 20 : mx0 + mw + 20] = (frame[:, mx0 - 20 : mx0 + mw + 20].astype(np.float32) * 0.35).astype(np.uint8)
            frame[:, mx0 : mx0 + mw] = view[:H, :mw]
            cv2.line(frame, (mx0, 0), (mx0, H), COL_VANILLA_GOLD, 2)
            cv2.line(frame, (mx0 + mw, 0), (mx0 + mw, H), COL_VANILLA_GOLD, 2)
            self.particles.draw(frame, t, intensity=0.46)
            ca = min(ease_out_cubic(tl / 0.45), smoothstep((5.89 - tl) / 0.35))
            blit_roi(frame, self.ov_map_card, dx=int((1.0 - ease_out_cubic(tl / 0.45)) * 42), alpha=ca)
            if tl < 0.35:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.35) ** 2.0 * 0.36)
            return self._finish(frame, t, vig=0.28)

        # ACT III-B — COASTAL EXPRESS TRAIN INTACT -> RUINED (21.09 -> 25.79s)
        if t < 25.79:
            tl = t - 21.09
            if tl < 2.15:
                frame = self._seq_clip("build/journey-train-coastal-v2-preview/anim_train_intact", "f_", 0, 62, tl / 2.15, 1.03, 1.08, 12, -18, 0, 0, sx, sy, zp, 0.0)
                self._blit_lower_third_anim(frame, self.lt_train_intact, tl, 2.35)
            elif tl < 2.60:
                af = self._seq_clip("build/journey-train-coastal-v2-preview/anim_train_intact", "f_", 62, 74, (tl - 2.15) / 0.45, 1.08, 1.09, -18, -22, 0, 0, sx, sy, zp, 0.0)
                bf = self._seq_clip("build/journey-train-coastal-v2-preview/anim_train_ruined", "f_", 30, 42, (tl - 2.15) / 0.45, 1.03, 1.04, 15, 10, 0, 0, sx, sy, zp, 0.0)
                frame = self._cross_rail_wipe(af, bf, (tl - 2.15) / 0.45)
            else:
                tl2 = tl - 2.60
                frame = self._seq_clip("build/journey-train-coastal-v2-preview/anim_train_ruined", "f_", 42, 95, tl2 / 2.10, 1.04, 1.10, 10, -24, 0, 0, sx, sy, zp, 0.0)
                self._blit_lower_third_anim(frame, self.lt_train_ruined, tl2, 2.10)
            return self._finish(frame, t, vig=0.30, scrim=True)

        # ACT IV — ARCHED CORRIDOR & INFINITE LIBRARY (25.79 -> 37.58s)
        if t < 28.15:
            tl = t - 25.79
            frame = self._seq_clip("build/stained-glass-sparrows-preview-v5", "frame_", 30, 120, tl / 2.36, 1.04, 1.10, -15, 15, 0, -8, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_sparrows, tl, 2.36)
            if tl < 0.25:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.25) ** 2 * 0.42, (200, 232, 255))
            return self._finish(frame, t, scrim=True)
        if t < 30.49:
            tl = t - 28.15
            frame = self._seq_clip("build/unframed-portrait-verify/gif/gif_frames", "frame_", 16, 120, tl / 2.34, 1.03, 1.09, 10, -22, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_portrait, tl, 2.34)
            return self._finish(frame, t, scrim=True)
        if t < 31.68:
            tl = t - 30.49
            frame = self._seq_clip("build/timewarp-pocketwatch-gif-v3/frames/seq_timewarp_pocketwatch", "f_", 55, 155, tl / 1.19, 1.04, 1.10, -10, 14, 0, 0, sx, sy, zp, 0.0)
            self._blit_lower_third_anim(frame, self.lt_pocketwatch, tl, 1.19)
            return self._finish(frame, t, scrim=True)
        if t < 32.88:
            tl = t - 31.68
            frame = self._seq_clip("build/journey-monsters-gif-20261128/frames/seq_arsonist", "f_", 74, 118, tl / 1.20, 1.05, 1.12, 12, -16, 0, 0, sx, sy, zp, 0.0)
            self._blit_lower_third_anim(frame, self.lt_arsonist, tl, 1.20)
            return self._finish(frame, t, scrim=True)
        if t < 35.23:
            tl = t - 32.88
            frame = self._seq_clip("build/eclipse-devourer-v55-gif/frames/seq_eclipse_devourer", "f_", 95, 225, tl / 2.35, 1.03, 1.10, -8, -26, 8, -10, sx, sy, zp, 0.0)
            self._blit_lower_third_anim(frame, self.lt_eclipse_dev, tl, 2.35)
            if tl < 0.25:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.25) ** 2 * 0.35, (255, 168, 102))
            return self._finish(frame, t, vig=0.40, scrim=True)
        if t < 36.40:
            tl = t - 35.23
            frame = self._seq_clip("build/misprint-type-imps-verify/gif/gif_frames", "frame_", 20, 96, tl / 1.17, 1.03, 1.09, -12, 10, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_imps, tl, 1.17)
            return self._finish(frame, t, scrim=True)
        if t < 37.58:
            tl = t - 36.40
            frame = self._seq_clip("build/vakuu-library-gif/frames/seq_vakuu_library", "f_", 30, 130, tl / 1.18, 1.04, 1.11, 10, -18, 0, -6, sx, sy, zp, 0.0)
            self._blit_lower_third_anim(frame, self.lt_vakuu, tl, 1.18)
            return self._finish(frame, t, scrim=True)

        # ACT V — COASTAL RAILWAY ELITES & OLD ACT REWORKS (37.58 -> 53.78s)
        if t < 39.93:
            tl = t - 37.58
            frame = self._seq_clip("build/brake-fiend-actions/preview", "frame_", 60, 195, tl / 2.35, 1.04, 1.11, -18, 18, 0, 0, sx, sy, zp)
            if tl < 0.28:
                prev = self._seq_clip("build/vakuu-library-gif/frames/seq_vakuu_library", "f_", 130, 135, tl / 0.28, 1.11, 1.12, sharpen=0.0)
                frame = self._cross_rail_wipe(prev, frame, tl / 0.28)
            self._blit_lower_third_anim(frame, self.lt_brake, tl, 2.35)
            return self._finish(frame, t, scrim=True)
        if t < 40.91:
            tl = t - 39.93
            frame = self._seq_clip("build/ticket-inspector-actions/preview", "frame_", 70, 155, tl / 0.98, 1.04, 1.09, -8, 12, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_inspector, tl, 0.98)
            return self._finish(frame, t, scrim=True)
        if t < 41.89:
            tl = t - 40.91
            frame = self._seq_clip("build/dining-car-waiter-actions/preview", "frame_", 60, 155, tl / 0.98, 1.04, 1.09, 12, -12, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_waiter, tl, 0.98)
            return self._finish(frame, t, scrim=True)
        if t < 42.88:
            tl = t - 41.89
            frame = self._seq_clip("build/teapot-seagull-actions/preview", "frame_", 80, 175, tl / 0.99, 1.04, 1.10, -14, 14, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_seagull, tl, 0.99)
            return self._finish(frame, t, scrim=True)
        if t < 46.98:
            tl = t - 42.88
            if tl < 2.95:
                frame = self._seq_clip("build/coalbelly-furnace-verify/gif/gif_frames", "frame_", 12, 136, tl / 2.95, 1.03, 1.09, 10, -18, 0, 0, sx, sy, zp)
            else:
                frame = ken_burns(self.seq.get_still("docs/previews/coalbelly-furnace-03-whistle-cannon.png"), 1.05 + 0.06 * ((tl - 2.95) / 1.15) + zp, -12, 0, sx, sy)
            self._blit_lower_third_anim(frame, self.lt_furnace, tl, 4.10)
            if tl < 0.28:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.28) ** 2 * 0.48, (255, 172, 82))
            return self._finish(frame, t, scrim=True)
        if t < 51.73:
            tl = t - 46.98
            if tl < 3.35:
                frame = self._seq_clip("build/corsair-galleon-verify/gif/gif_frames", "frame_", 8, 152, tl / 3.35, 1.03, 1.09, -12, 18, 4, -8, sx, sy, zp)
            else:
                frame = self._seq_clip("build/corsair-galleon-verify/gif/gif_closeup_frames", "frame_", 60, 145, (tl - 3.35) / 1.40, 1.04, 1.11, 0, -16, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_corsair, tl, 4.75)
            if tl < 0.34:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.34) ** 2.2 * 0.56, (255, 212, 128))
            return self._finish(frame, t, scrim=True)
        if t < 53.78:
            tl = t - 51.73
            if tl < 1.15:
                frame = self._seq_clip("build/overgrowth-hanging-verify/gif/moth", "frame_", 20, 118, tl / 1.15, 1.04, 1.10, 0, -14, 0, 0, sx, sy, zp)
            else:
                frame = self._seq_clip("build/overgrowth-hanging-verify/gif/worms", "frame_", 18, 102, (tl - 1.15) / 0.90, 1.04, 1.10, -12, 12, 0, 0, sx, sy, zp)
            self._blit_lower_third_anim(frame, self.lt_reworks, tl, 2.05)
            return self._finish(frame, t, scrim=True)

        # ACT VI — BOSS I: BEAST OF IMAGINATION (53.78 -> 75.18s)
        if t < 56.05:
            tl = t - 53.78
            frame = ken_burns(self.bg_starry_dark, 1.12 - 0.07 * ease_out_cubic(tl / 2.27) + zp, 24 * (tl / 2.27), -10 * (tl / 2.27), sx, sy)
            self.particles.draw(frame, t, intensity=0.90, color=(255, 224, 134))
            blit_roi(frame, self.ov_boss1_card, dx=int(sx * 0.35), dy=int(sy * 0.35), alpha=min(ease_out_quart(tl / 0.28), smoothstep((2.27 - tl) / 0.25)))
            if tl < 0.36:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.36) ** 2.2 * 0.72, (240, 218, 155))
            return self._finish(frame, t, vig=0.45)

        if t < 64.93:
            if t < 61.08:
                u = (t - 56.05) / (61.08 - 56.05)
                wf_idx = int(round(u * 129))
                raw = self.seq.get_seq_frame("build/imagination-beast-actions/worlds-preview", "wf_", wf_idx, True, 0.25)
                frame = ken_burns(raw, 1.03 + 0.045 * u + zp, math.sin(u * math.pi) * -14, 0, sx, sy)
            else:
                tl_a = t - 61.08
                u = tl_a / (64.93 - 61.08)
                wf_idx = int(round(130 + u * 25))
                raw = self.seq.get_seq_frame("build/imagination-beast-actions/worlds-preview", "wf_", wf_idx, True, 0.25)
                frame = ken_burns(raw, 1.05 + 0.045 * u + zp, 0, 0, sx, sy)
                if tl_a < 0.62:
                    frame = apply_crt_glitch(frame, (1.0 - tl_a / 0.62) ** 1.3 * 0.92, seed=fi)
                elif tl_a > 3.10:
                    frame = apply_crt_glitch(frame, ((tl_a - 3.10) / 0.75) * 0.38, seed=fi)
            for lo, hi, broi in self.world_badges:
                if lo <= wf_idx <= hi:
                    blit_roi(frame, broi, alpha=0.96)
                    break
            self._blit_lower_third_anim(frame, self.lt_beast_worlds, t - 56.05, 8.70)
            if t >= 64.68:
                frame = apply_six_blade_shutter(frame, ease_out_cubic((t - 64.68) / 0.19))
            return self._finish(frame, t, vig=0.26, scrim=True)

        if t < 70.23:
            tl = t - 64.93
            if tl < 1.35:
                frame = ken_burns(self.seq.get_still("build/imagination-beast-actions/worlds-preview/world_realism_4p.png"),
                                  1.07 - 0.04 * ease_out_cubic(tl / 1.35) + zp, 0, 0, sx, sy)
            else:
                frame = self._seq_clip("build/imagination-beast-actions/realism-ocean-preview", "ro_", 0, 59, (tl - 1.35) / 3.95, 1.03, 1.09, -12, 18, 0, 0, sx, sy, zp)
            frame = add_cold_doc_grade(frame, 0.30)
            apply_viewfinder_brackets(frame, min(1.0, tl / 0.45))
            blit_roi(frame, self.badge_realism, alpha=min(1.0, ease_out_cubic(tl / 0.25)))
            self._blit_lower_third_anim(frame, self.lt_realism, tl, 5.30)
            if tl < 0.24:
                frame = apply_six_blade_shutter(frame, 1.0 - ease_out_quart(tl / 0.24))
            return self._finish(frame, t, vig=0.34, scrim=True)

        if t < 75.18:
            tl = t - 70.23
            if tl < 1.65:
                u = tl / 1.65
                card = self.seq.get_seq_frame("build/imagination-beast-actions/deconstructed-card-preview", "decon_card_", int(round(10 + u * 105)), False)
                frame = composite_card_vfx_panel(self.bg_corridor_dark, card, self.tex_filigree, (242, 162, 92), 0.99 + 0.03 * u)
                blit_roi(frame, self.ov_aff_decon, alpha=min(1.0, tl / 0.18))
            elif tl < 3.25:
                tl2 = tl - 1.65
                u = tl2 / 1.60
                card = self.seq.get_seq_frame("build/imagination-beast-actions/ascii-card-preview", "card_", int(round(u * 47)), False)
                frame = composite_card_vfx_panel(self.bg_ascii_dark, card, self.tex_filigree, COL_CYAN, 0.99 + 0.03 * u)
                if tl2 < 0.25:
                    frame = apply_crt_glitch(frame, (1.0 - tl2 / 0.25) * 0.72, seed=fi)
                blit_roi(frame, self.ov_aff_ascii, alpha=min(1.0, tl2 / 0.16))
            else:
                tl3 = tl - 3.25
                u = tl3 / 1.70
                card = self.seq.get_seq_frame("build/sun-and-moon-actions/preview/anim_melting_card", "f_", int(round(6 + u * 52)), False)
                frame = composite_card_vfx_panel(self.bg_eclipse_dark, card, self.tex_filigree, COL_AMBER, 0.99 + 0.03 * u)
                blit_roi(frame, self.ov_aff_melt, alpha=min(1.0, tl3 / 0.16))
            blit_roi(frame, self.filigree_card_vfx, dx=(W - 1590) // 2, dy=(H - 770) // 2 + 22, alpha=0.62)
            self.particles.draw(frame, t, intensity=0.45)
            return self._finish(frame, t, vig=0.32)

        # ACT VII — BOSS II: SUN, MOON & SOLUNAR (75.18 -> 88.73s)
        if t < 77.53:
            tl = t - 75.18
            frame = cv2.addWeighted(
                ken_burns(self.bg_moon_dark, 1.12 - 0.06 * ease_out_cubic(tl / 2.35) + zp, -20 * (tl / 2.35), 0, sx, sy), 0.45,
                ken_burns(self.bg_eclipse_dark, 1.05 + 0.05 * (tl / 2.35)), 0.65, 0)
            self.particles.draw(frame, t, intensity=0.92, color=(255, 198, 120))
            blit_roi(frame, self.ov_boss2_card, dx=int(sx * 0.35), dy=int(sy * 0.35), alpha=min(ease_out_quart(tl / 0.28), smoothstep((2.35 - tl) / 0.24)))
            if tl < 0.38:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.38) ** 2.2 * 0.80, (255, 206, 138))
            return self._finish(frame, t, vig=0.44)
        if t < 79.88:
            tl = t - 77.53
            frame = self._seq_clip("build/sun-and-moon-actions/preview/anim_sun_and_moon", "f_", 18, 128, tl / 2.35, 1.03, 1.09, 0, 0, 8, -14, sx, sy, zp, 0.0)
            self._blit_lower_third_anim(frame, self.lt_moon, tl, 2.35)
            if tl < 0.25:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.25) ** 2 * 0.38, (150, 206, 255))
            return self._finish(frame, t, scrim=True)
        if t < 82.23:
            tl = t - 79.88
            frame = self._seq_clip("build/sun-and-moon-actions/preview/anim_sun_phase", "f_", 15, 125, tl / 2.35, 1.03, 1.10, 0, 0, -4, -18, sx, sy, zp, 0.0)
            self._blit_lower_third_anim(frame, self.lt_sun, tl, 2.35)
            if tl < 0.30:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.30) ** 2 * 0.56, (255, 224, 140), cy_frac=0.22)
            return self._finish(frame, t, scrim=True)
        if t < 88.73:
            tl = t - 82.23
            if tl < 1.35:
                frame = ken_burns(self.seq.get_still("docs/previews/sun_and_moon_phase3/eclipse_03_diamond_ring.png"),
                                  1.10 - 0.05 * ease_out_cubic(tl / 1.35) + zp, 0, 12 * (tl / 1.35), sx, sy)
            else:
                frame = self._seq_clip("build/sun-and-moon-actions/preview/anim_eclipse_phase", "f_", 48, 179, (tl - 1.35) / 5.15, 1.03, 1.11, 0, 0, 8, -16, sx, sy, zp, 0.0)
            self.particles.draw(frame, t, intensity=0.58, color=(255, 188, 110))
            self._blit_lower_third_anim(frame, self.lt_solunar, tl, 6.50)
            if tl < 0.48:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.48) ** 2.1 * 0.94, (255, 238, 198), cy_frac=0.26)
            return self._finish(frame, t, vig=0.30, scrim=True)

        # =====================================================================
        # ACT VIII-A — DEDICATED POTION DROP, WAVE RAIN & VANILLA TOOLTIP (88.73 -> 95.18s)
        # =====================================================================
        if t < 95.18:
            return self._render_potion_showcase(t - 88.73, t, sx, sy)

        # =====================================================================
        # ACT VIII-B — 23 NEW EVENT RELICS (95.18 -> 97.25s)
        # =====================================================================
        if t < 97.25:
            tl = t - 95.18
            frame = ken_burns(self.bg_starry_dark, 1.04 + 0.03 * (tl / 2.07) + zp, -20 * tl, 0, sx * 0.4, sy * 0.4)
            fa = min(ease_out_cubic(tl / 0.22), smoothstep((2.07 - tl) / 0.18))
            for st, spd, yy in zip(self.relic_strips, [-185.0, 175.0], [278, 566]):
                hw = st.shape[1] // 2
                off = int((tl * spd) % hw)
                blit_rgba_arr(frame, st[:, off : off + W], 0, yy, alpha=fa)
            self.particles.draw(frame, t, intensity=0.60)
            blit_roi(frame, self.ov_relics_hdr, alpha=fa)
            self._blit_lower_third_anim(frame, self.ov_relics_tip, tl, 2.07)
            return self._finish(frame, t, vig=0.34)

        # =====================================================================
        # ACT VIII-C — +52 CARDS IN GENUINE VANILLA STS2 CARD FRAMES (97.25 -> 99.33s)
        # =====================================================================
        if t < 99.33:
            tl = t - 97.25
            u = tl / 2.08
            frame = ken_burns(self.bg_eclipse_dark, 1.03 + 0.04 * u + zp, 0, -14 * u, sx * 0.4, sy * 0.4)
            fa = min(ease_out_cubic(tl / 0.22), smoothstep((2.08 - tl) / 0.18))
            hw = self.vanilla_cards_strip.shape[1] // 2
            off = int((tl * 640.0) % hw)
            blit_rgba_arr(frame, self.vanilla_cards_strip[:, off : off + W], 0, 260, alpha=fa)
            self.particles.draw(frame, t, intensity=0.55)
            blit_roi(frame, self.ov_cards_hdr, alpha=fa)
            self._blit_lower_third_anim(frame, self.ov_cards_tip, tl, 2.08)
            if tl < 0.24:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.24) ** 2 * 0.36)
            return self._finish(frame, t, vig=0.34)

        # =====================================================================
        # ACT VIII-D — EVENTS: PURE RAPID ARTWORK FLASH REEL (99.33 -> 102.76s)
        # =====================================================================
        if t < 102.76:
            tl = t - 99.33
            dur = 3.43
            n_ev = len(self.event_flash_frames)  # 16 live 3440x1616 artworks!
            # Subtle accelerating flash curve (~0.25s -> ~0.18s each!)
            pos_f = ((tl / dur) ** 1.12) * n_ev
            ev_i = min(n_ev - 1, int(pos_f))
            sub_u = pos_f - ev_i
            src = self.event_flash_frames[ev_i]
            # Crisp dynamic zoom punch per artwork flash + alternate slight pan
            dir_s = 1.0 if (ev_i % 2 == 0) else -1.0
            frame = ken_burns(src, 1.02 + 0.075 * ease_out_cubic(sub_u), dir_s * 18.0 * sub_u, -8.0 * sub_u, sx * 0.3, sy * 0.3)
            # Tiny 1-2 frame shutter/white-gold snap on each cut for exhilarating trailer energy!
            if sub_u < 0.14:
                fl = (1.0 - sub_u / 0.14) ** 2 * 0.18
                frame = np.clip(frame.astype(np.float32) + np.array([255.0, 236.0, 198.0], np.float32) * fl, 0, 255).astype(np.uint8)
            self._blit_lower_third_anim(frame, self.lt_events_flash, tl, dur)
            return self._finish(frame, t, vig=0.26, scrim=True)

        # =====================================================================
        # ACT VIII-E — SYSTEMS & PERFORMANCE IN VANILLA HOVER_TIP BOXES (102.76 -> 106.26s)
        # =====================================================================
        if t < 106.26:
            tl = t - 102.76
            u = tl / 3.50
            frame = ken_burns(self.bg_corridor_dark, 1.04 + 0.04 * u, -24 * u, 0)
            self.particles.draw(frame, t, intensity=0.52)
            fout = smoothstep((3.50 - tl) / 0.24)
            blit_roi(frame, self.ov_sys_hdr, alpha=min(ease_out_cubic(tl / 0.24), fout))
            for idx, troi in enumerate(self.sys_tile_rois):
                dt = tl - idx * 0.10
                if dt > 0:
                    pop = ease_out_cubic(dt / 0.22)
                    blit_roi(frame, troi, dy=int((1.0 - pop) * 26), alpha=min(pop, fout))
            la = min(ease_out_cubic((tl - 0.38) / 0.28), fout)
            blit_roi(frame, self.ov_locks_strip, dy=int((1.0 - ease_out_cubic((tl - 0.38) / 0.28)) * 18), alpha=la)
            return self._finish(frame, t, vig=0.34)

        # =====================================================================
        # ACT IX — CLIMAX DUAL DEATH FINALES & END CARD (106.26 -> 120.00s)
        # =====================================================================
        if t < 110.93:
            tl = t - 106.26
            u = tl / 4.67
            raw = self.seq.get_seq_frame("build/imagination-beast-actions/death-preview", "frame_", int(round((u ** 1.08) * 88)), True, 0.24)
            frame = ken_burns(raw, 1.03 + 0.08 * u + zp, 0, -10 * u, sx, sy)
            self.particles.draw(frame, t, intensity=0.85, color=(255, 228, 175))
            blit_roi(frame, self.ov_death_beast, alpha=min(smoothstep(tl / 0.35), smoothstep((4.67 - tl) / 0.30)))
            if tl < 0.32:
                frame = add_anamorphic_flash(frame, (1.0 - tl / 0.32) ** 2 * 0.68)
            return self._finish(frame, t, vig=0.28, scrim=True)

        if t < 113.90:
            tl = t - 110.93
            u = tl / 2.97
            frame = self._seq_clip("build/sun-and-moon-actions/preview/anim_death_finale", "f_", 0, 75, u, 1.03, 1.11, 0, 0, 8, -18, sx, sy, zp, 0.0)
            self.particles.draw(frame, t, intensity=0.95, color=(255, 236, 175))
            blit_roi(frame, self.ov_death_sm, alpha=min(smoothstep(tl / 0.30), smoothstep((2.50 - tl) / 0.45)))
            if tl > 2.15:
                frame = add_anamorphic_flash(frame, ((tl - 2.15) / 0.82) ** 2.0, (255, 240, 200), cy_frac=0.35)
            return self._finish(frame, t, vig=0.24 * (1.0 - max(0.0, (tl - 2.2) / 0.77)))

        # END CARD (113.90 -> 120.00s)
        tl = t - 113.90
        u = tl / 6.10
        vf = self.seq.get_video_frame("build/journey-rest-site/journey_corridor_rest_site_clouds_ambient_1080p60.mp4", 3600 + int(round(tl * FPS)))
        frame = np.clip(ken_burns(vf, 1.07 - 0.045 * smoothstep(u) + zp, 0, 14 * u, sx, sy).astype(np.float32) * 0.34, 0, 255).astype(np.uint8)
        self.particles.draw(frame, t, intensity=0.82, color=(255, 224, 146))
        blit_roi(frame, self.ov_end_base, alpha=ease_out_cubic(tl / 0.55))
        if t >= 116.18:
            ts = t - 116.18
            sa = ease_out_cubic(ts / 0.35)
            blit_roi(frame, self.ov_end_stinger, dy=int((1.0 - sa) * 14), alpha=sa)
            if ts < 0.55:
                frame = add_anamorphic_flash(frame, (1.0 - ts / 0.55) ** 2.4 * 0.36, cy_frac=0.52)
        if tl < 0.85:
            frame = add_anamorphic_flash(frame, (1.0 - tl / 0.85) ** 2.3 * 0.96, (255, 240, 200), cy_frac=0.40)
        frame = self._finish(frame, t, vig=0.40)
        if t >= 118.25:
            frame = (frame.astype(np.float32) * (1.0 - smootherstep((t - 118.25) / 1.68))).astype(np.uint8)
        return frame

    def _finish(self, frame: np.ndarray, t: float, vig: float = 0.34, scrim: bool = False) -> np.ndarray:
        f = frame.astype(np.float32)
        if scrim:
            f *= self.bot_scrim
        if vig > 0.01:
            if abs(vig - 0.36) < 0.03:
                f *= self.vig
            else:
                f *= (1.0 - (1.0 - self.vig) * (vig / 0.36))
        return np.clip(f, 0, 255).astype(np.uint8)


# ---------------------------------------------------------------------------
# Entrypoint
# ---------------------------------------------------------------------------
def render_keyframe_sheets(renderer: TrailerRenderer, out_dir: Path) -> None:
    times = [
        2.5, 7.6, 11.4, 16.5, 20.2, 22.1, 24.5, 26.8,
        29.2, 32.3, 34.0, 37.0, 38.7, 44.5, 48.2, 52.3,
        54.6, 57.2, 59.4, 61.3, 64.80, 66.0, 71.0, 72.5,
        74.2, 76.1, 78.6, 81.0, 82.8, 85.5,
        # Close QA on NEW Potion Drop -> Bounce -> Wave -> Multi-Column Grid + Native HoverTip!
        88.96, 89.10, 89.42, 90.28, 90.75, 91.50, 92.60, 94.30,
        # Relics, Vanilla-framed Cards, Rapid Event-Art Flashes, Vanilla Systems, Climax & End!
        96.1, 98.2, 99.5, 100.4, 101.6, 104.5, 108.4, 112.2, 114.8, 117.1,
    ]
    cw, ch = 480, 270
    for si, chunk in enumerate((times[:24], times[24:])):
        rows = math.ceil(len(chunk) / 4)
        canvas = Image.new("RGB", (cw * 4, ch * rows), (8, 8, 12))
        d = ImageDraw.Draw(canvas)
        for i, ts in enumerate(chunk):
            fr = renderer.render_frame(min(N_FRAMES - 1, int(round(ts * FPS))))
            tile = Image.fromarray(fr).resize((cw, ch), Image.Resampling.LANCZOS)
            x, y = (i % 4) * cw, (i // 4) * ch
            canvas.paste(tile, (x, y))
            d.rectangle([x, y, x + 98, y + 22], fill=(0, 0, 0))
            d.text((x + 6, y + 4), f"t={ts:6.2f}s", fill=(255, 224, 120))
        sp = out_dir / f"trailer_qa_sheet_{si + 1}.png"
        canvas.save(sp)
        print(f"Saved {sp} ({sp.stat().st_size / 1048576:.2f} MiB)")

    # Save 4 full-res 1920x1080 hero QA snapshots for close typography & vanilla frame inspection!
    for tag, ts in [("qa_title_1080p", 11.8), ("qa_potion_grid_1080p", 92.6), ("qa_cards_1080p", 98.2), ("qa_sys_1080p", 104.5)]:
        fr = renderer.render_frame(int(round(ts * FPS)))
        Image.fromarray(fr).save(out_dir / f"{tag}.png")
        print(f"Saved {tag}.png")


def encode_full_video(renderer: TrailerRenderer, audio_wav: Path, out_mp4: Path,
                      crf: int = 15, preset: str = "medium") -> None:
    if not audio_wav.is_file():
        raise FileNotFoundError(f"Master audio WAV missing: {audio_wav}")
    out_mp4.parent.mkdir(parents=True, exist_ok=True)
    cmd = [
        "ffmpeg", "-y", "-v", "warning",
        "-f", "rawvideo", "-vcodec", "rawvideo",
        "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS),
        "-i", "pipe:0",
        "-i", str(audio_wav),
        "-map", "0:v:0", "-map", "1:a:0",
        "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
        "-c:v", "libx264", "-profile:v", "high", "-level:v", "4.2",
        "-preset", preset, "-crf", str(crf),
        "-x264-params", "aq-mode=3:colorprim=bt709:transfer=bt709:colormatrix=bt709:ref=4:bframes=4",
        "-color_primaries", "bt709", "-color_trc", "bt709", "-colorspace", "bt709", "-color_range", "tv",
        "-c:a", "aac", "-b:a", "320k", "-ar", "48000", "-ac", "2",
        "-movflags", "+faststart",
        "-t", f"{DURATION_SEC:.3f}",
        str(out_mp4),
    ]
    print(f"Launching FFmpeg encode -> {out_mp4} ({N_FRAMES} frames @ {FPS} fps, CRF {crf}, {preset})...", flush=True)
    proc = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    assert proc.stdin is not None
    t0 = time.perf_counter()
    try:
        for fi in range(N_FRAMES):
            proc.stdin.write(renderer.render_frame(fi).tobytes())
            if (fi + 1) % 300 == 0 or fi + 1 == N_FRAMES:
                el = time.perf_counter() - t0
                fps_now = (fi + 1) / max(1e-6, el)
                eta = (N_FRAMES - fi - 1) / max(1e-6, fps_now)
                print(f"  [{fi + 1:4d}/{N_FRAMES}] {100*(fi+1)/N_FRAMES:5.1f}%  "
                      f"elapsed={el:6.1f}s  speed={fps_now:5.1f} fps  eta={eta:5.1f}s", flush=True)
    finally:
        proc.stdin.close()
    rc = proc.wait()
    if rc != 0:
        raise RuntimeError(f"FFmpeg exited with code {rc}")
    el = time.perf_counter() - t0
    print(f"ENCODE COMPLETE in {el:.1f}s! Size: {out_mp4.stat().st_size / 1048576:.2f} MiB", flush=True)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=r"d:\Things\Things-Workspace\STS2_Things")
    ap.add_argument("--audio", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer\v3_trailer_audio_master.wav")
    ap.add_argument("--out", default=r"d:\Things\Things-Workspace\STS2_Things\build\trailer\sts2_things_v3_0_0_trailer_1080p60.mp4")
    ap.add_argument("--qa-dir", default=r"C:\Users\adner\.gemini\antigravity\brain\0cf8d1d9-e8df-459e-8241-4259b29237be\scratch")
    ap.add_argument("--preview-keyframes", action="store_true")
    ap.add_argument("--crf", type=int, default=15)
    ap.add_argument("--preset", default="medium")
    args = ap.parse_args()

    renderer = TrailerRenderer(Path(args.repo))
    try:
        if args.preview_keyframes:
            render_keyframe_sheets(renderer, Path(args.qa_dir))
        else:
            encode_full_video(renderer, Path(args.audio), Path(args.out), crf=args.crf, preset=args.preset)
    finally:
        renderer.seq.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
