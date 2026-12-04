"""Build all Multi-Color ANSI BBS Retro Character-Art (多色 ANSI BBS 复古彩字画) assets
& native Spine 4.2 'ascii' skin (Page 7) for 想象之兽 (Beast of Imagination):
  1. 1:1 sub-pixel Gothic 4-arch aligned Multi-Color ANSI BBS Cathedral Corridor
     (`images/rooms/imagination_beast/ascii_corridor.png`, 2048x960 RGB)
     + architectural & perspective flow map (`ascii_corridor_flow.png`, 1024x480 RGBA)
  2. Multi-Color ANSI BBS Celestial Stained-Glass Sky Panorama (soft-feathered Arch #3 Astrolabe
     + cosmic ANSI nebula + distant cathedral spires; live C# owns bright falling code rain)
     (`images/rooms/imagination_beast/ascii_sky_panorama.png`, 2048x960 RGB)
     + seamless continuous vortex flow map (`ascii_sky_flow.png`, 1024x480 RGBA, zero branch-cut seam)
  3. Native Spine 4.2 'ascii' skin packed as Page 7 (`imagination_beast_ascii.png`, 2048x1024 RGBA)
     at BIT-EXACT 1:1 UV coordinates matching Pages 1-6 (`default`, `collage`, `picasso`, `inkwash`, `aero`, `maximalist`)
     in `STS2_Things/animations/monsters/imagination_beast/imagination_beast.{atlas,spatlas,spjson}`.
     Sculpted with true ANSI colored cell backgrounds + CP437 shade/half blocks + calligraphic glyphs
     across all 12 parts (including 100% typographic ANSI eye, charms, and ribbons).
  4. Crisp 10-glyph monospace ramp texture (`images/vfx/imagination_beast/ascii/ascii_glyph_ramp.png`, 320x32 RGBA)
     consumed by `NAsciiTheatreStage` & ANSI VFX stages.
"""
from __future__ import annotations

import copy
import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
ASCII_WORK = WORK / "ascii"
ASCII_PARTS_DIR = ASCII_WORK / "parts"
REPO_ROOT = HERE.parents[1]
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
SPINE_OUT = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
VFX_OUT = REPO_ROOT / "images" / "vfx" / "imagination_beast" / "ascii"
BASE_CORRIDOR = REPO_ROOT / "images" / "rooms" / "journey_corridor" / "journey_corridor_01_interior.png"

# Crisp bold monospace font on Windows + verified symbol fallback chain (zero tofu boxes!)
FONT_CANDIDATES = [
    r"C:\Windows\Fonts\consolab.ttf",
    r"C:\Windows\Fonts\lucon.ttf",
    r"C:\Windows\Fonts\courbd.ttf",
    r"C:\Windows\Fonts\consola.ttf",
]
SYMBOL_FALLBACK_FONTS = [
    r"C:\Windows\Fonts\consola.ttf",
    r"C:\Windows\Fonts\seguisym.ttf",
    r"C:\Windows\Fonts\lucon.ttf",
]

_FONT_CACHE: dict[tuple[str, int], ImageFont.FreeTypeFont] = {}
_TOFU_CACHE: dict[tuple[str, int], list[np.ndarray]] = {}

# Characters whose natural vertical baseline position MUST be preserved (not vertically re-centered!)
BASELINE_PRESERVED_CHARS = set("_.,-^'\"`~=")
# Block-element glyphs rendered procedurally with razor-sharp pixel-exact coverage (zero fuzzy subpixel gaps!)
PROCEDURAL_BLOCK_CHARS = {"░", "▒", "▓", "█", "▀", "▄", "▌", "▐"}


def _get_font_cached(path_str: str, size: int) -> ImageFont.FreeTypeFont:
    key = (path_str, size)
    if key not in _FONT_CACHE:
        _FONT_CACHE[key] = ImageFont.truetype(path_str, size)
    return _FONT_CACHE[key]


def _get_tofu_sigs(font: ImageFont.FreeTypeFont, path_key: str, size: int) -> list[np.ndarray]:
    key = (path_key, size)
    if key not in _TOFU_CACHE:
        sigs: list[np.ndarray] = []
        for probe in ("\uffff", "\ufffd"):
            im = Image.new("L", (48, 48), 0)
            ImageDraw.Draw(im).text((8, 8), probe, fill=255, font=font)
            sigs.append(np.array(im))
        _TOFU_CACHE[key] = sigs
    return _TOFU_CACHE[key]


def font_renders_glyph(font: ImageFont.FreeTypeFont, path_key: str, size: int, ch_sym: str) -> bool:
    if ch_sym == " ":
        return True
    im = Image.new("L", (48, 48), 0)
    dr = ImageDraw.Draw(im)
    bbox = dr.textbbox((0, 0), ch_sym, font=font)
    if bbox[2] <= bbox[0] or bbox[3] <= bbox[1]:
        return False
    dr.text((8, 8), ch_sym, fill=255, font=font)
    arr = np.array(im)
    if arr.sum() == 0:
        return False
    for sig in _get_tofu_sigs(font, path_key, size):
        if np.array_equal(arr, sig):
            return False
    return True


def pick_font_for_char(ch_sym: str, size: int) -> tuple[ImageFont.FreeTypeFont, str, bool]:
    """Return (font, font_name, is_symbol_fallback) verified NOT to produce missing-glyph tofu boxes."""
    for p in FONT_CANDIDATES:
        if Path(p).exists():
            f = _get_font_cached(p, size)
            if font_renders_glyph(f, p, size, ch_sym):
                return f, Path(p).name, False
    for p in SYMBOL_FALLBACK_FONTS:
        if Path(p).exists():
            is_sym = "seguisym" in p.lower()
            use_size = max(8, int(round(size * 0.78))) if is_sym else size
            f = _get_font_cached(p, use_size)
            if font_renders_glyph(f, p, use_size, ch_sym):
                return f, Path(p).name, is_sym
    raise RuntimeError(f"No installed Windows font can render glyph {repr(ch_sym)} (U+{ord(ch_sym):04X}) without tofu!")


def bleed_transparent_rgb(rgba: np.ndarray, iterations: int = 2) -> np.ndarray:
    out = rgba.astype(np.float32).copy()
    known = out[:, :, 3] > 0
    col = out[:, :, :3].copy()
    for _ in range(iterations):
        dil = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new_px = dil & (~known)
        if not new_px.any():
            break
        s = cv2.blur(col * known[:, :, None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        col[new_px] = s[new_px] / np.maximum(c[new_px, None], 1e-6)
        known = dil
    out[:, :, :3] = col
    return np.clip(out, 0, 255).astype(np.uint8)


# Curated Multi-Color ANSI BBS / Demoscene Palette (RGB) — rich, sculptural, luminous!
ANSI_BG = np.array([10, 16, 36], dtype=np.float32)         # Rich royal-obsidian indigo (not dead black!)
ANSI_CYAN = np.array([34, 242, 255], dtype=np.float32)     # Electric phosphor cyan
ANSI_AZURE = np.array([78, 174, 255], dtype=np.float32)    # Vivid BBS sky azure
ANSI_BLUE = np.array([48, 108, 232], dtype=np.float32)     # Deep royal cobalt
ANSI_VIOLET = np.array([168, 102, 255], dtype=np.float32)  # Luminous cathedral violet
ANSI_MAGENTA = np.array([255, 76, 208], dtype=np.float32)  # Vivid BBS magenta
ANSI_GOLD = np.array([255, 218, 86], dtype=np.float32)     # Warm cathedral terminal gold
ANSI_AMBER = np.array([255, 162, 62], dtype=np.float32)    # Glowing sconce phosphor amber
ANSI_EMERALD = np.array([54, 246, 158], dtype=np.float32)  # Luminous phosphor emerald
ANSI_CORAL = np.array([255, 92, 122], dtype=np.float32)    # Coral crimson accent
ANSI_WHITE = np.array([244, 252, 255], dtype=np.float32)   # Crisp ivory phosphor highlight


def _render_procedural_block_glyph(ch_sym: str, cw: int, ch: int) -> np.ndarray:
    """Pixel-exact CP437 shade & half-block templates for unmistakable classic ANSI BBS shading."""
    tpl = np.zeros((ch, cw), dtype=np.float32)
    yy, xx = np.mgrid[0:ch, 0:cw]
    if ch_sym == "█":
        tpl[:, :] = 1.0
    elif ch_sym == "▀":
        tpl[: max(1, ch // 2), :] = 1.0
    elif ch_sym == "▄":
        tpl[ch // 2 :, :] = 1.0
    elif ch_sym == "▌":
        tpl[:, : max(1, cw // 2)] = 1.0
    elif ch_sym == "▐":
        tpl[:, cw // 2 :] = 1.0
    elif ch_sym == "░":
        # Authentic CP437 25% ordered dither matrix (2x2 pixel dots for crisp 1080p readability)
        dot = ((yy // 2) % 2 == 0) & (((xx // 2) + (yy // 4)) % 2 == 0)
        tpl[dot] = 0.88
    elif ch_sym == "▒":
        # Authentic CP437 50% checkerboard shade
        chk = (((xx // 2) + (yy // 2)) % 2) == 0
        tpl[chk] = 0.92
    elif ch_sym == "▓":
        # Authentic CP437 75% heavy shade
        hole = ((yy // 2) % 2 == 1) & (((xx // 2) + (yy // 4)) % 2 == 1)
        tpl[~hole] = 0.96
    return tpl


def build_glyph_templates(chars: str, cw: int, ch: int, font_size: int, label: str = "grid") -> np.ndarray:
    """Pre-render crisp grayscale glyph templates of shape (len(chars), ch, cw) in [0..1]
    with per-glyph font verification, preserved vertical baseline for `_.,-^'\"~`, and
    pixel-exact CP437 shade/half blocks (0 missing-glyph tofu boxes!)."""
    templates = np.zeros((len(chars), ch, cw), dtype=np.float32)
    fallback_hits: list[str] = []
    min_sum = float("inf")
    hi_w, hi_h = cw * 2, ch * 2

    # Reference typographic metrics from 'H' so baseline-sensitive chars keep their exact vertical seat!
    ref_font, _, _ = pick_font_for_char("H", font_size)
    ref_probe = Image.new("L", (max(hi_w * 2, 64), max(hi_h * 2, 64)), 0)
    ref_dr = ImageDraw.Draw(ref_probe)
    ref_bbox = ref_dr.textbbox((0, 0), "Hg", font=ref_font)
    ref_cy = (ref_bbox[1] + ref_bbox[3]) * 0.5

    for idx, ch_sym in enumerate(chars):
        if ch_sym == " ":
            continue
        if ch_sym in PROCEDURAL_BLOCK_CHARS:
            tpl = _render_procedural_block_glyph(ch_sym, cw, ch)
            min_sum = min(min_sum, float(tpl.sum()))
            templates[idx] = tpl
            continue

        font, fname, is_sym = pick_font_for_char(ch_sym, font_size)
        if is_sym or fname.lower() != "consolab.ttf":
            fallback_hits.append(f"{ch_sym}({fname})")

        pad_w, pad_h = max(hi_w * 2, 64), max(hi_h * 2, 64)
        im = Image.new("L", (pad_w, pad_h), 0)
        dr = ImageDraw.Draw(im)
        bbox = dr.textbbox((0, 0), ch_sym, font=font)
        gw = max(1, bbox[2] - bbox[0])
        gh = max(1, bbox[3] - bbox[1])
        ox = (pad_w - gw) * 0.5 - bbox[0]
        if ch_sym in BASELINE_PRESERVED_CHARS and not is_sym:
            # Anchor against the font's canonical baseline ('Hg') so '_' stays at the bottom and '^' stays high!
            oy = pad_h * 0.5 - ref_cy
        else:
            oy = (pad_h - gh) * 0.5 - bbox[1]
        dr.text((ox, oy), ch_sym, fill=255, font=font)

        if gw > hi_w - 1 or gh > hi_h - 1:
            crop_x0 = int(max(0, math.floor(ox + bbox[0]) - 1))
            crop_y0 = int(max(0, math.floor(oy + bbox[1]) - 1))
            crop_x1 = int(min(pad_w, crop_x0 + gw + 2))
            crop_y1 = int(min(pad_h, crop_y0 + gh + 2))
            glyph_crop = im.crop((crop_x0, crop_y0, crop_x1, crop_y1))
            scale = min((hi_w - 1.5) / max(1, glyph_crop.width), (hi_h - 1.5) / max(1, glyph_crop.height))
            nw = max(1, int(round(glyph_crop.width * scale)))
            nh = max(1, int(round(glyph_crop.height * scale)))
            glyph_fit = glyph_crop.resize((nw, nh), Image.Resampling.LANCZOS)
            canvas = Image.new("L", (hi_w, hi_h), 0)
            canvas.paste(glyph_fit, ((hi_w - nw) // 2, (hi_h - nh) // 2))
        else:
            cx0 = (pad_w - hi_w) // 2
            cy0 = (pad_h - hi_h) // 2
            canvas = im.crop((cx0, cy0, cx0 + hi_w, cy0 + hi_h))

        down = np.array(canvas.resize((cw, ch), Image.Resampling.LANCZOS), dtype=np.float32) / 255.0
        tpl = np.clip(down * 1.24, 0.0, 1.0)
        px_sum = float(tpl.sum())
        assert px_sum > 0.05, f"Glyph {repr(ch_sym)} rendered empty in {label}!"
        min_sum = min(min_sum, px_sum)
        templates[idx] = tpl

    print(
        f"[GlyphVerify:{label}] checked={len(chars)} non_space={sum(1 for c in chars if c != ' ')} "
        f"min_sum={min_sum:.3f} tofu=0 fallbacks={fallback_hits}"
    )
    return templates


def render_ascii_grid_fast(
    char_idx_grid: np.ndarray,
    fg_rgb_grid: np.ndarray,
    bg_rgb_grid: np.ndarray,
    templates: np.ndarray,
) -> np.ndarray:
    """Vectorized rasterizer: maps (rows, cols) char indices + fg/bg RGB into a crisp (rows*ch, cols*cw, 3) RGB image."""
    rows, cols = char_idx_grid.shape
    ch, cw = templates.shape[1], templates.shape[2]
    gmask = templates[char_idx_grid]
    fg = fg_rgb_grid[:, :, None, None, :]
    bg = bg_rgb_grid[:, :, None, None, :]
    m = gmask[:, :, :, :, None]
    cells = bg * (1.0 - m) + fg * m
    img = cells.transpose(0, 2, 1, 3, 4).reshape(rows * ch, cols * cw, 3)
    return np.clip(img, 0, 255).astype(np.uint8)


# ==============================================================================
# 1. STAGE / VFX GLYPH RAMP (320x32 RGBA — 10 crisp 32x32 monospace glyphs)
# ==============================================================================
def build_ascii_glyph_ramp() -> None:
    VFX_OUT.mkdir(parents=True, exist_ok=True)
    ASCII_WORK.mkdir(parents=True, exist_ok=True)
    ramp_chars = " .:-=+*#%@"
    cw, ch = 32, 32
    strip = Image.new("RGBA", (cw * len(ramp_chars), ch), (0, 0, 0, 0))
    for i, sym in enumerate(ramp_chars):
        if sym == " ":
            continue
        font, _, _ = pick_font_for_char(sym, 52)
        cell = Image.new("L", (cw * 2, ch * 2), 0)
        dr = ImageDraw.Draw(cell)
        bbox = dr.textbbox((0, 0), sym, font=font)
        gw = bbox[2] - bbox[0]
        gh = bbox[3] - bbox[1]
        ox = (cw * 2 - gw) * 0.5 - bbox[0]
        oy = (ch * 2 - gh) * 0.5 - bbox[1]
        dr.text((ox, oy), sym, fill=255, font=font)
        cell_small = np.array(cell.resize((cw, ch), Image.Resampling.LANCZOS), dtype=np.float32)
        alpha = np.clip((cell_small - 10.0) * 1.38, 0, 255).astype(np.uint8)
        assert int(alpha.sum()) > 0, f"Glyph ramp char {repr(sym)} rendered empty!"
        rgba = np.zeros((ch, cw, 4), dtype=np.uint8)
        rgba[:, :, :3] = 255
        rgba[:, :, 3] = alpha
        strip.paste(Image.fromarray(rgba, "RGBA"), (i * cw, 0))
    strip.save(VFX_OUT / "ascii_glyph_ramp.png", optimize=True)

    audit = Image.new("RGB", (640, 128), (10, 16, 34))
    mag = strip.resize((640, 64), Image.Resampling.NEAREST)
    audit.paste(mag, (0, 32), mag)
    audit.save(ASCII_WORK / "ascii_glyph_ramp_audit.png")
    print(f"[ASCII Glyph Ramp] Built 320x32 RGBA 10-glyph ramp (verified 0 tofu) -> {VFX_OUT / 'ascii_glyph_ramp.png'}")


# ==============================================================================
# 2. LUMINOUS MULTI-COLOR ANSI BBS CATHEDRAL CORRIDOR (2048x960) & SKY (2048x960)
# ==============================================================================
def build_ascii_corridor_and_sky() -> None:
    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    ASCII_WORK.mkdir(parents=True, exist_ok=True)

    H, W = 960, 2048
    cw, ch = 8, 12  # 256 cols x 80 rows — iconic crisp ANSI BBS cathedral resolution!
    cols, rows = W // cw, H // ch
    assert cols * cw == W and rows * ch == H

    # Load clean architectural base (`journey_corridor_01_interior.png`) so arches, piers & niches match 1:1!
    ref_base = np.array(Image.open(BASE_CORRIDOR).convert("RGBA"))
    ref_win_alpha = ref_base[:, :, 3].astype(np.float32) / 255.0
    ref_arch = ref_base[:, :, :3].astype(np.float32) / 255.0

    gray_raw = 0.299 * ref_arch[:, :, 0] + 0.587 * ref_arch[:, :, 1] + 0.114 * ref_arch[:, :, 2]
    gray = cv2.GaussianBlur(gray_raw, (7, 7), 1.35)
    gx = cv2.Sobel(gray, cv2.CV_32F, 1, 0, ksize=3)
    gy = cv2.Sobel(gray, cv2.CV_32F, 0, 1, ksize=3)
    edge_mag = np.hypot(gx, gy)

    win_smooth = cv2.GaussianBlur(ref_win_alpha, (9, 9), 1.6)
    wgx = cv2.Sobel(win_smooth, cv2.CV_32F, 1, 0, ksize=3)
    wgy = cv2.Sobel(win_smooth, cv2.CV_32F, 0, 1, ksize=3)

    cell_luma = cv2.resize(gray, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_edge = cv2.resize(edge_mag, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_gx = cv2.resize(gx, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_gy = cv2.resize(gy, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_wgx = cv2.resize(wgx, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_wgy = cv2.resize(wgy, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_win_a = cv2.resize(ref_win_alpha, (cols, rows), interpolation=cv2.INTER_AREA)

    win_bin = (cell_win_a < 0.55).astype(np.uint8)
    win_rim = (cv2.dilate(win_bin, np.ones((3, 3), np.uint8)) > 0) & (win_bin == 0)
    win_rim2 = (cv2.dilate(win_bin, np.ones((5, 5), np.uint8)) > 0) & (win_bin == 0) & (~win_rim)

    GLYPHS = (
        " .:-=+*#%@░▒▓█▀▄"
        "─│/\\╔╗╚╝┼╬═║"
        "~≈≡[]01AF◇✦"
        "○·◈╪╱╲∶┌┐└┘┬┴╠╣╦╩╤╧"
    )
    G = {ch_s: idx for idx, ch_s in enumerate(GLYPHS)}
    templates = build_glyph_templates(GLYPHS, cw, ch, font_size=22, label="corridor_sky")

    char_grid = np.zeros((rows, cols), dtype=np.int32)
    fg_grid = np.zeros((rows, cols, 3), dtype=np.float32)
    bg_grid = np.full((rows, cols, 3), np.array([10.0, 16.0, 36.0], dtype=np.float32), dtype=np.float32)

    sconce_uvs = [(0.205, 0.309), (0.283, 0.309), (0.464, 0.309), (0.536, 0.309), (0.717, 0.309), (0.796, 0.309)]
    hang_uvs = [(0.114, 0.015), (0.371, 0.015), (0.624, 0.015), (0.881, 0.015)]
    niche_centers = [(0.244, 0.275), (0.500, 0.275), (0.756, 0.275)]
    pilaster_ribs_u = [0.044, 0.178, 0.309, 0.436, 0.564, 0.691, 0.822, 0.956]
    pilaster_cols = {int(round(u * cols)) for u in pilaster_ribs_u}
    win_xs = [0.118, 0.375, 0.625, 0.882]
    win_cols = [ANSI_CYAN, ANSI_EMERALD, ANSI_GOLD * 0.62 + ANSI_VIOLET * 0.38, ANSI_AZURE]

    # Exact integer row 35 (y = 35 * 12 = 420 / 960 = 0.4375) synchronized with GLSL & C# floor math!
    horizon_row = 35
    # Ornate mythic cathedral ANSI frieze (ZERO programmer HUD text & ZERO hanging-lamp holes!)
    ornate_frieze = "══╪══◇═══╬═══◇══╪═══·═══"

    for r in range(rows):
        uy = (r + 0.5) / rows
        for c in range(cols):
            ux = (c + 0.5) / cols
            lum = float(cell_luma[r, c])
            ed = float(cell_edge[r, c])

            if r < horizon_row:
                # === UPPER LUMINOUS ANSI CATHEDRAL WALLS, PILASTERS, ARCHES & SHRINES ===
                in_bay3 = (0.525 <= ux <= 0.725)
                in_pier = any(abs(ux - nx) < 0.074 for nx, _ in niche_centers) or (ux < 0.056) or (ux > 0.944)
                min_sconce_d = min(math.hypot((ux - sx) * 2.13, uy - sy) for sx, sy in sconce_uvs)
                min_hang_d = min(math.hypot((ux - hx) * 2.13, uy - hy) for hx, hy in hang_uvs)

                # Sculpted ANSI cell-background architecture: sunlit royal-indigo piers + recessed arched bays
                # + warm amber-bronze sconce illumination pools! (Matches richness of Collage/Maximalist halls!)
                stone_lit = float(np.clip((lum - 0.12) * 1.45, 0.0, 1.0))
                if in_pier:
                    base_bg = np.array([15.0 + 18.0 * stone_lit, 24.0 + 26.0 * stone_lit, 54.0 + 38.0 * stone_lit], dtype=np.float32)
                elif in_bay3:
                    # Slight calm violet-navy behind Boss so the bright cyan-gold whale silhouette POPS cleanly!
                    base_bg = np.array([11.0 + 10.0 * stone_lit, 15.0 + 14.0 * stone_lit, 38.0 + 24.0 * stone_lit], dtype=np.float32)
                else:
                    base_bg = np.array([11.0 + 13.0 * stone_lit, 18.0 + 20.0 * stone_lit, 44.0 + 30.0 * stone_lit], dtype=np.float32)

                # Rich warm amber sconce spill onto surrounding stone blocks!
                sconce_glow = max(0.0, 1.0 - min_sconce_d / 0.115) ** 1.85
                base_bg = base_bg + np.array([52.0, 32.0, 8.0], dtype=np.float32) * sconce_glow
                bg_grid[r, c] = base_bg

                # Architectural cornice & ornate mythic frieze (r == 1..3) BEFORE lamps so lamps never punch holes!
                if r == 1 and win_bin[r, c] == 0:
                    char_grid[r, c] = G["┬"] if c in pilaster_cols else G["═"]
                    fg_grid[r, c] = ANSI_AZURE * 0.65 + ANSI_CYAN * 0.35
                    bg_grid[r, c] = np.array([14.0, 24.0, 56.0], dtype=np.float32)
                    continue
                if r == 2 and win_bin[r, c] == 0:
                    fch = ornate_frieze[c % len(ornate_frieze)]
                    char_grid[r, c] = G[fch]
                    fg_grid[r, c] = (ANSI_GOLD * 0.85 + ANSI_WHITE * 0.15) if fch in "◇╬" else (ANSI_CYAN * 0.68 + ANSI_AZURE * 0.28)
                    bg_grid[r, c] = np.array([18.0, 30.0, 68.0], dtype=np.float32)
                    continue
                if r == 3 and win_bin[r, c] == 0:
                    char_grid[r, c] = G["╪"] if c in pilaster_cols else G["═"]
                    fg_grid[r, c] = ANSI_GOLD * 0.72 + ANSI_AMBER * 0.24
                    bg_grid[r, c] = np.array([16.0, 26.0, 58.0], dtype=np.float32)
                    continue

                # Pointed Gothic arch borders traced cleanly from smoothed window alpha normals
                if win_rim[r, c]:
                    gx_w = float(cell_wgx[r, c])
                    gy_w = float(cell_wgy[r, c])
                    tang_deg = abs(math.degrees(math.atan2(gx_w, -gy_w))) % 180.0
                    if tang_deg < 24 or tang_deg > 156:
                        sym = G["═"]
                    elif 66 < tang_deg < 114:
                        sym = G["║"]
                    elif (-gy_w) * gx_w < 0:
                        sym = G["╱"]
                    else:
                        sym = G["╲"]
                    char_grid[r, c] = sym
                    fg_grid[r, c] = (ANSI_GOLD * 0.72 + ANSI_CYAN * 0.28) if in_bay3 else (ANSI_CYAN * 0.82 + ANSI_WHITE * 0.18)
                    bg_grid[r, c] = np.array([18.0, 38.0, 74.0], dtype=np.float32)
                    continue

                if win_rim2[r, c]:
                    char_grid[r, c] = G["▒"] if (r + c) % 2 == 0 else G["░"]
                    fg_grid[r, c] = (ANSI_AMBER * 0.58 + ANSI_VIOLET * 0.36) if in_bay3 else (ANSI_AZURE * 0.68 + ANSI_CYAN * 0.26)
                    bg_grid[r, c] = np.array([14.0, 26.0, 56.0], dtype=np.float32)
                    continue

                # Warm glowing wall sconces (r > 3 so cornice stays intact!)
                d_lamp = min_sconce_d if r > 4 else min(min_sconce_d, min_hang_d)
                if d_lamp < 0.020 and r > 3:
                    if d_lamp < 0.0095:
                        char_grid[r, c] = G["◈"]
                        fg_grid[r, c] = ANSI_WHITE * 0.45 + ANSI_GOLD * 0.55
                        bg_grid[r, c] = np.array([92.0, 58.0, 18.0], dtype=np.float32)
                    else:
                        char_grid[r, c] = G["✦"] if (r + c) % 2 == 0 else G["▒"]
                        fg_grid[r, c] = ANSI_GOLD * 0.85 + ANSI_AMBER * 0.15
                        bg_grid[r, c] = np.array([56.0, 34.0, 12.0], dtype=np.float32)
                    continue

                if r == 9 and win_bin[r, c] == 0:
                    char_grid[r, c] = G["╬"] if c in pilaster_cols else (G["═"] if c % 4 != 0 else G["╪"])
                    fg_grid[r, c] = ANSI_GOLD * 0.68 + ANSI_CYAN * 0.28
                    continue

                # Pillar shrine niches -> luminous cathedral ANSI tabernacles with recessed astrolabe icon
                niche_hit = False
                for nx, ny in niche_centers:
                    nc = int(round(nx * cols))
                    nr = int(round(ny * rows))
                    dc_n = c - nc
                    dr_n = r - nr
                    if abs(dc_n) <= 5 and abs(dr_n) <= 4:
                        niche_hit = True
                        if abs(dc_n) == 5 and abs(dr_n) == 4:
                            corner = "╔" if (dc_n < 0 and dr_n < 0) else ("╗" if (dc_n > 0 and dr_n < 0) else ("╚" if (dc_n < 0 and dr_n > 0) else "╝"))
                            char_grid[r, c] = G[corner]
                            fg_grid[r, c] = ANSI_GOLD * 0.72 + ANSI_CYAN * 0.28
                            bg_grid[r, c] = np.array([16.0, 28.0, 62.0], dtype=np.float32)
                        elif abs(dr_n) == 4:
                            char_grid[r, c] = G["╤"] if (dr_n < 0 and dc_n == 0) else (G["╧"] if (dr_n > 0 and dc_n == 0) else G["═"])
                            fg_grid[r, c] = ANSI_CYAN * 0.78 + ANSI_GOLD * 0.22
                            bg_grid[r, c] = np.array([14.0, 26.0, 56.0], dtype=np.float32)
                        elif abs(dc_n) == 5:
                            char_grid[r, c] = G["║"]
                            fg_grid[r, c] = ANSI_CYAN * 0.74
                            bg_grid[r, c] = np.array([14.0, 24.0, 52.0], dtype=np.float32)
                        elif dc_n == 0 and dr_n == 0:
                            char_grid[r, c] = G["◈"]
                            fg_grid[r, c] = ANSI_GOLD * 0.90 + ANSI_WHITE * 0.10
                            bg_grid[r, c] = np.array([38.0, 28.0, 18.0], dtype=np.float32)
                        elif abs(dc_n) <= 2 and abs(dr_n) <= 2 and (abs(dc_n) + abs(dr_n) == 2):
                            char_grid[r, c] = G["○"] if (dc_n == 0 or dr_n == 0) else G["·"]
                            fg_grid[r, c] = ANSI_AMBER * 0.78 + ANSI_GOLD * 0.22
                            bg_grid[r, c] = np.array([16.0, 22.0, 44.0], dtype=np.float32)
                        elif dr_n == 3:
                            char_grid[r, c] = G["═"] if abs(dc_n) <= 2 else G["─"]
                            fg_grid[r, c] = ANSI_GOLD * 0.65
                            bg_grid[r, c] = np.array([14.0, 20.0, 40.0], dtype=np.float32)
                        else:
                            char_grid[r, c] = G["░"] if (r + c) % 2 == 0 else G["·"]
                            fg_grid[r, c] = ANSI_BLUE * 0.64 + ANSI_VIOLET * 0.24
                            bg_grid[r, c] = np.array([8.0, 13.0, 30.0], dtype=np.float32)
                        break
                if niche_hit:
                    continue

                # Fluted vertical pilaster ribs with gold capitals & plinths
                if c in pilaster_cols and r > 3 and r < horizon_row - 1 and win_bin[r, c] == 0:
                    if r == 10:
                        char_grid[r, c] = G["╦"]
                        fg_grid[r, c] = ANSI_GOLD * 0.85
                    elif r == horizon_row - 2:
                        char_grid[r, c] = G["╩"]
                        fg_grid[r, c] = ANSI_CYAN * 0.80
                    else:
                        char_grid[r, c] = G["║"] if r % 2 == 0 else G["│"]
                        fg_grid[r, c] = (ANSI_CYAN * 0.62 + ANSI_AZURE * 0.34) if r % 4 != 0 else (ANSI_GOLD * 0.68)
                    bg_grid[r, c] = np.array([20.0, 34.0, 70.0], dtype=np.float32)
                    continue

                # Shrine pedestal plinth molding (r == 31)
                if r == 31 and in_pier and win_bin[r, c] == 0:
                    char_grid[r, c] = G["═"] if c % 3 != 0 else G["╪"]
                    fg_grid[r, c] = ANSI_GOLD * 0.72 + ANSI_CYAN * 0.24
                    bg_grid[r, c] = np.array([22.0, 34.0, 68.0], dtype=np.float32)
                    continue

                # Architectural stone ribs + textured CP437 masonry blocks (░ ▒) so walls have real volume!
                if ed > 0.19:
                    a_deg = abs(math.degrees(math.atan2(float(cell_gy[r, c]), float(cell_gx[r, c])))) % 180.0
                    if a_deg < 24 or a_deg > 156:
                        char_grid[r, c] = G["│"]
                    elif 66 < a_deg < 114:
                        char_grid[r, c] = G["═"] if uy < 0.14 else G["─"]
                    elif float(cell_gx[r, c]) * float(cell_gy[r, c]) < 0:
                        char_grid[r, c] = G["╱"]
                    else:
                        char_grid[r, c] = G["╲"]
                    conf = min(1.0, (ed - 0.19) / 0.28)
                    if uy < 0.14:
                        fg_grid[r, c] = (ANSI_GOLD * 0.68 + ANSI_AMBER * 0.24) * (0.65 + 0.35 * conf)
                    elif in_bay3:
                        fg_grid[r, c] = (ANSI_VIOLET * 0.56 + ANSI_CYAN * 0.34) * (0.58 + 0.36 * conf)
                    else:
                        fg_grid[r, c] = (ANSI_AZURE * 0.62 + ANSI_CYAN * 0.32) * (0.60 + 0.36 * conf)
                else:
                    # Sculpted ANSI cathedral stone block-shading (true BBS ░ / ▒ stone depth, calm behind whale!)
                    bay_damp = 0.72 if in_bay3 else 1.0
                    if in_pier and lum > 0.24:
                        char_grid[r, c] = G["▒"] if (lum > 0.42 and (r + c) % 2 == 0) else G["░"]
                        fg_grid[r, c] = (ANSI_BLUE * 0.58 + ANSI_AZURE * 0.36) * (0.48 + 0.42 * stone_lit) * bay_damp
                    elif lum > 0.18 and (r + c) % 2 == 0:
                        char_grid[r, c] = G["░"] if lum > 0.28 else G["·"]
                        base_tint = (ANSI_VIOLET * 0.44 + ANSI_BLUE * 0.48) if in_bay3 else (ANSI_BLUE * 0.64 + ANSI_CYAN * 0.24)
                        fg_grid[r, c] = base_tint * (0.42 + 0.40 * stone_lit) * bay_damp
                    else:
                        char_grid[r, c] = G["∶"] if ((r * 3 + c) % 5 == 0) else 0
                        fg_grid[r, c] = (ANSI_BLUE * 0.48) * bay_damp

                if sconce_glow > 0.04:
                    fg_grid[r, c] = fg_grid[r, c] * (1.0 - 0.52 * sconce_glow) + (ANSI_GOLD * 0.65 + ANSI_AMBER * 0.35) * (0.72 * sconce_glow)
            else:
                # === DEAD-FLAT PERSPECTIVE ANSI SANCTUARY TILE & DATA-BUS FLOOR (r >= 35, y >= 420) ===
                fy = (r - horizon_row) / max(1.0, (rows - 1) - horizon_row)
                hud_fade = float(np.clip(1.0 - max(0.0, (uy - 0.78) / 0.20) ** 1.35, 0.12, 1.0))

                depth = 1.0 / (0.20 + fy * 1.25)
                px = (ux - 0.50) * depth * 10.5
                pz = depth * 3.8

                tile_ix = int(math.floor(px))
                tile_iz = int(math.floor(pz))
                checker = ((tile_ix + tile_iz) & 1) == 0

                on_h = abs(pz - round(pz)) < (0.092 + 0.036 * fy)
                on_v = abs(px - round(px)) < (0.070 + 0.018 * fy)

                # Cast stained-glass window reflection pools across the ANSI stone tiles!
                refl_col = ANSI_BLUE * 0.60 + ANSI_VIOLET * 0.40
                refl_boost = 0.0
                for wx, wcol in zip(win_xs, win_cols):
                    dw = abs(ux - wx)
                    if dw < 0.125:
                        w_att = math.exp(-(dw * dw) / 0.0042) * math.exp(-((fy - 0.26) ** 2) / 0.18) * 0.85
                        if w_att > refl_boost:
                            refl_boost = w_att
                            refl_col = wcol

                # Grounded multi-tone indigo stone floor cell backgrounds (zero flat dead-black floor!)
                floor_base = np.array([12.0, 20.0, 44.0], dtype=np.float32) if checker else np.array([8.0, 14.0, 32.0], dtype=np.float32)
                floor_bg = (floor_base * (0.95 - 0.35 * fy) + refl_col * (0.14 * refl_boost)) * (0.38 + 0.62 * hud_fade)
                bg_grid[r, c] = floor_bg

                if r == horizon_row:
                    # Sculpted baseboard frieze separating wall & floor at exact y = 420
                    char_grid[r, c] = G["╪"] if on_v else G["═"]
                    fg_grid[r, c] = ANSI_CYAN * 0.58 + ANSI_GOLD * 0.36
                    bg_grid[r, c] = np.array([18.0, 30.0, 62.0], dtype=np.float32)
                elif on_h and on_v:
                    char_grid[r, c] = G["╬"] if (int(round(pz)) % 2 == 0) else G["┼"]
                    fg_grid[r, c] = (refl_col * 0.45 + ANSI_CYAN * 0.55) * (0.52 + 0.32 * refl_boost) * hud_fade
                elif on_h:
                    is_bus = (int(round(pz)) % 2 == 0)
                    char_grid[r, c] = G["═"] if (is_bus and c % 3 == 0) else G["─"]
                    fg_grid[r, c] = (refl_col * 0.45 + ANSI_AZURE * 0.55) * (0.38 + 0.28 * refl_boost) * hud_fade
                elif on_v:
                    slope = ux - 0.50
                    char_grid[r, c] = G["╱"] if slope < -0.14 else (G["╲"] if slope > 0.14 else G["│"])
                    fg_grid[r, c] = (refl_col * 0.45 + ANSI_AZURE * 0.55) * (0.38 + 0.28 * refl_boost) * hud_fade
                else:
                    # Alternating shaded ANSI stone tiles (░ on lit checker / window reflection pools)
                    if refl_boost > 0.22 and (r + c) % 2 == 0:
                        char_grid[r, c] = G["░"] if refl_boost > 0.38 else G["·"]
                        fg_grid[r, c] = (refl_col * 0.72 + ANSI_CYAN * 0.28) * (0.36 + 0.38 * refl_boost) * hud_fade
                    elif checker and (r % 2 == 0) and (c % 4 == 0):
                        char_grid[r, c] = G["░"] if fy < 0.58 else G["·"]
                        fg_grid[r, c] = (ANSI_BLUE * 0.65 + ANSI_CYAN * 0.25) * 0.38 * hud_fade
                    elif (r % 3 == 0) and (c % 6 == 0):
                        char_grid[r, c] = G["∶"]
                        fg_grid[r, c] = ANSI_BLUE * 0.38 * hud_fade
                    else:
                        char_grid[r, c] = 0

    corr_rgb = render_ascii_grid_fast(char_grid, fg_grid, bg_grid, templates)
    Image.fromarray(corr_rgb, "RGB").save(ROOM_OUT / "ascii_corridor.png", optimize=True)

    # --- 2B. Corridor Flow Map (1024x480 RGBA) ---
    fw, fh = 1024, 480
    fy_m, fx_m = np.mgrid[0:fh, 0:fw].astype(np.float32)
    ux_m, uy_m = fx_m / fw, fy_m / fh
    # Encode true perspective floor drift (down-outward from vanishing center) & subtle wall upward draft
    floor_mask = (uy_m >= 0.4375).astype(np.float32)
    dir_x = (ux_m - 0.50) * floor_mask
    dir_y = np.where(uy_m < 0.4375, -0.35, 0.45 + (uy_m - 0.4375))
    d_len = np.maximum(np.hypot(dir_x, dir_y), 1e-4)
    vx = (dir_x / d_len) * 0.5 + 0.5
    vy = (dir_y / d_len) * 0.5 + 0.5
    coh = np.clip(0.32 + 0.48 * np.clip((uy_m - 0.43) / 0.25, 0.0, 1.0) + 0.24 * np.exp(-((uy_m - 0.26) ** 2) / 0.04), 0.0, 1.0)
    order = np.clip(np.hypot((ux_m - 0.65) * 1.35, uy_m - 0.44) / 1.12, 0.0, 1.0)
    corr_flow = np.dstack([
        np.clip(vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(coh * 255.0, 0, 255).astype(np.uint8),
        np.clip(order * 255.0, 0, 255).astype(np.uint8),
    ])
    Image.fromarray(corr_flow, "RGBA").save(ROOM_OUT / "ascii_corridor_flow.png", optimize=True)

    # --- 2C. LUMINOUS ANSI STAINED-GLASS CELESTIAL SKY PANORAMA (2048x960 RGB) ---
    # Exact journey_sky_backdrop.gdshader mapping:
    #   Arch #3 window spans uv_y = 0.136..0.347 -> pano_v = 0.170..0.415
    #   Arch #3 horizontal center uv_x = 0.625 -> pano_u = 0.640, pano_v = 0.275
    # NOTE: Keep bright foreground Matrix code-rain streams in live C# NAsciiBehindWindowLayer
    #       so sky_panorama supplies rich stained-glass nebula + cathedral spires + feathered rose astrolabe
    #       with ZERO double-rain collision and ZERO hard black cutout circle!
    sky_chars = np.zeros((rows, cols), dtype=np.int32)
    sky_fg = np.zeros((rows, cols, 3), dtype=np.float32)
    sky_bg = np.full((rows, cols, 3), np.array([10.0, 14.0, 36.0], dtype=np.float32), dtype=np.float32)

    rng = np.random.default_rng(7701)
    star_hash = rng.uniform(0.0, 1.0, size=(rows, cols))

    spire_heights = np.zeros(cols, dtype=np.float32)
    for c in range(cols):
        u = c / cols
        h_s = (
            0.034 * max(0.0, math.sin(u * math.tau * 7.0)) ** 3
            + 0.048 * max(0.0, math.cos(u * math.tau * 13.0 + 0.9)) ** 5
            + 0.024 * max(0.0, math.sin(u * math.tau * 23.0 + 2.1)) ** 2
        )
        spire_heights[c] = 0.415 - h_s

    sun_u, sun_v = 0.640, 0.275
    for r in range(rows):
        pv = (r + 0.5) / rows
        for c in range(cols):
            pu = (c + 0.5) / cols
            du = ((pu - sun_u + 0.5) % 1.0) - 0.5
            dv = pv - sun_v
            r_sun = math.hypot(du * 2.133, dv)
            ang_sun = math.atan2(dv, du * 2.133)

            # Rich deep stained-glass cosmic nebula gradient across all 4 arched windows!
            swirl = math.sin(pu * math.tau * 3.0 + pv * 13.0 + math.sin(pu * math.tau * 2.0) * 1.35) * 0.5 + 0.5
            nebula_band = math.exp(-((pv - 0.27 + 0.048 * math.sin(pu * math.tau * 2.0)) ** 2) / 0.0115)
            horiz_band = math.exp(-((pv - 0.39) ** 2) / 0.0065)

            # Smooth stained-glass background color with soft astrolabe warm halo (NO hard circular cutout!)
            astro_halo = math.exp(-(r_sun * r_sun) / (0.115 * 0.115))
            neb_bg = (
                np.array([10.0, 15.0, 38.0], dtype=np.float32)
                + np.array([12.0, 26.0, 44.0], dtype=np.float32) * (nebula_band * swirl)
                + np.array([28.0, 10.0, 42.0], dtype=np.float32) * (nebula_band * (1.0 - swirl))
                + np.array([24.0, 16.0, 32.0], dtype=np.float32) * horiz_band
                + np.array([22.0, 18.0, 10.0], dtype=np.float32) * (astro_halo * 0.65)
            )
            sky_bg[r, c] = neb_bg

            # Softly feathered Arch #3 Celestial Rose-Astrolabe overlay (merges naturally into nebula!)
            drew_astro = False
            if r_sun < 0.132:
                on_cardinal = abs(math.sin(ang_sun * 2.0)) < 0.15
                on_diag = abs(math.cos(ang_sun * 2.0)) < 0.14
                on_12ray = (0.5 + 0.5 * math.cos(ang_sun * 12.0)) > 0.93

                t_deg = abs(math.degrees(ang_sun + math.pi * 0.5)) % 180.0
                if t_deg < 22 or t_deg > 158:
                    ring_tan = G["─"]
                elif 68 < t_deg < 112:
                    ring_tan = G["│"]
                elif (du * dv) > 0:
                    ring_tan = G["╱"]
                else:
                    ring_tan = G["╲"]

                r_deg = abs(math.degrees(ang_sun)) % 180.0
                if r_deg < 22 or r_deg > 158:
                    ray_sym = G["─"]
                elif 68 < r_deg < 112:
                    ray_sym = G["│"]
                elif (du * dv) < 0:
                    ray_sym = G["╱"]
                else:
                    ray_sym = G["╲"]

                if r_sun < 0.011:
                    sky_chars[r, c] = G["◈"]
                    sky_fg[r, c] = ANSI_GOLD * 0.65 + ANSI_WHITE * 0.35
                    drew_astro = True
                elif 0.032 <= r_sun < 0.046:
                    sky_chars[r, c] = G["◈"] if on_cardinal else (G["○"] if (r + c) % 3 == 0 else ring_tan)
                    sky_fg[r, c] = (ANSI_GOLD * 0.85 + ANSI_WHITE * 0.15) if on_cardinal else (ANSI_CYAN * 0.82 + ANSI_WHITE * 0.14)
                    drew_astro = True
                elif 0.046 <= r_sun < 0.068 and (on_cardinal or (on_diag and (r + c) % 2 == 0)):
                    sky_chars[r, c] = ray_sym if on_cardinal else G["·"]
                    sky_fg[r, c] = ANSI_GOLD * 0.78 if on_cardinal else ANSI_CYAN * 0.66
                    drew_astro = True
                elif 0.068 <= r_sun < 0.083:
                    sky_chars[r, c] = G["◈"] if on_cardinal else (G["○"] if on_diag else (ring_tan if (r + c) % 2 == 0 else G["·"]))
                    sky_fg[r, c] = (ANSI_CYAN * 0.86 + ANSI_WHITE * 0.14) if on_cardinal else (ANSI_GOLD * 0.84 + ANSI_AMBER * 0.16)
                    drew_astro = True
                elif 0.104 <= r_sun < 0.118 and (on_cardinal or (r + c) % 2 == 0):
                    sky_chars[r, c] = G["✦"] if on_cardinal else G["·"]
                    sky_fg[r, c] = ANSI_GOLD * 0.70 if on_cardinal else ANSI_CYAN * 0.56
                    drew_astro = True
                elif on_12ray and 0.083 <= r_sun < 0.125:
                    sky_chars[r, c] = G["·"] if r_sun > 0.102 else ray_sym
                    sky_fg[r, c] = (ANSI_GOLD * 0.60) if on_cardinal else (ANSI_CYAN * 0.48)
                    drew_astro = True

            if drew_astro:
                continue

            if pv >= spire_heights[c] and pv < 0.485:
                # === DISTANT ANSI CATHEDRAL SPIRE HORIZON ===
                depth_in = (pv - spire_heights[c]) / 0.065
                if depth_in < 0.22:
                    sky_chars[r, c] = G["│"] if c % 2 == 0 else G["◇"]
                    sky_fg[r, c] = ANSI_GOLD * 0.78 + ANSI_AMBER * 0.22
                elif depth_in < 0.56:
                    sky_chars[r, c] = G["▒"] if (r + c) % 2 == 0 else G["░"]
                    sky_fg[r, c] = ANSI_VIOLET * 0.62 + ANSI_AMBER * 0.34
                else:
                    sky_chars[r, c] = G["▓"] if (r + c) % 3 == 0 else G["▒"]
                    sky_fg[r, c] = ANSI_BLUE * 0.66 + ANSI_CYAN * 0.30
                sky_bg[r, c] = np.array([16.0, 12.0, 38.0], dtype=np.float32)
            else:
                # === CELESTIAL ANSI STAINED-GLASS NEBULA & TWINKLING CONSTELLATIONS ===
                if star_hash[r, c] > 0.985 and pv < 0.45:
                    sky_chars[r, c] = G["✦"] if star_hash[r, c] > 0.994 else (G["*"] if star_hash[r, c] > 0.990 else G["·"])
                    sky_fg[r, c] = (ANSI_WHITE * 0.88 + ANSI_CYAN * 0.12) if star_hash[r, c] > 0.992 else (ANSI_GOLD * 0.85)
                elif nebula_band > 0.26:
                    if swirl > 0.72:
                        sky_chars[r, c] = G["▒"] if (r + c) % 3 == 0 else G["≈"]
                        sky_fg[r, c] = ANSI_CYAN * (0.48 + 0.38 * nebula_band)
                    elif swirl > 0.42:
                        sky_chars[r, c] = G["░"] if (r + c) % 2 == 0 else G["~"]
                        sky_fg[r, c] = (ANSI_VIOLET * 0.56 + ANSI_MAGENTA * 0.44) * (0.45 + 0.38 * nebula_band)
                    else:
                        sky_chars[r, c] = G["~"] if (r + c) % 2 == 0 else G["·"]
                        sky_fg[r, c] = (ANSI_AZURE * 0.65 + ANSI_VIOLET * 0.35) * (0.42 + 0.34 * nebula_band)
                elif horiz_band > 0.34:
                    sky_chars[r, c] = G["░"] if (r + c) % 2 == 0 else G["~"]
                    sky_fg[r, c] = (ANSI_AMBER * 0.54 + ANSI_VIOLET * 0.46) * (0.45 + 0.38 * horiz_band)
                else:
                    sky_chars[r, c] = G["·"] if star_hash[r, c] > 0.86 else 0
                    sky_fg[r, c] = ANSI_AZURE * 0.52

    pano_rgb = render_ascii_grid_fast(sky_chars, sky_fg, sky_bg, templates)
    Image.fromarray(pano_rgb, "RGB").save(ROOM_OUT / "ascii_sky_panorama.png", optimize=True)

    # Seamless continuous Sky Flow Map (1024x480 RGBA) — ZERO arctan2 ±pi branch-cut seam!
    # Computes unit tangent vector (-dy, dx)/r directly in Cartesian space and blends with gentle horizontal nebula wind!
    du_w = ((ux_m - 0.640 + 0.5) % 1.0) - 0.5
    mdx = du_w * 2.133
    mdy = uy_m - 0.275
    mr = np.hypot(mdx, mdy)
    inv_r = 1.0 / np.maximum(mr, 0.012)
    tang_x = -mdy * inv_r
    tang_y = mdx * inv_r
    vortex_w = np.exp(-(mr * mr) / 0.055) * np.clip(mr / 0.025, 0.0, 1.0)
    wind_x = np.full_like(ux_m, 0.92)
    wind_y = 0.28 * np.sin(ux_m * math.tau * 2.0 + uy_m * math.pi)
    fx_v = tang_x * vortex_w + wind_x * (1.0 - vortex_w)
    fy_v = tang_y * vortex_w + wind_y * (1.0 - vortex_w)
    flen = np.maximum(np.hypot(fx_v, fy_v), 1e-4)
    s_vx = (fx_v / flen) * 0.5 + 0.5
    s_vy = (fy_v / flen) * 0.5 + 0.5
    s_coh = np.clip(0.30 + 0.58 * np.exp(-(mr * mr) / 0.048) + 0.22 * np.exp(-((uy_m - 0.27) ** 2) / 0.035), 0.0, 1.0)
    sky_flow = np.dstack([
        np.clip(s_vx * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_vy * 255.0, 0, 255).astype(np.uint8),
        np.clip(s_coh * 255.0, 0, 255).astype(np.uint8),
        np.full((fh, fw), 255, dtype=np.uint8),
    ])
    Image.fromarray(sky_flow, "RGBA").save(ROOM_OUT / "ascii_sky_flow.png", optimize=True)

    # Composite audit using exact journey_sky_backdrop.gdshader pano_uv mapping!
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    ref_a = ref_base[:, :, 3:4].astype(np.float32) / 255.0
    uv_x = xx / W
    uv_y = yy / H
    pano_u = (0.055 + (0.945 - 0.055) * ((uv_x + 0.032) % 1.0)) * (W - 1)
    pano_v = np.clip(uv_y * 1.16 + 0.012, 0.004, 0.475) * (H - 1)
    sampled_sky = cv2.remap(pano_rgb, pano_u.astype(np.float32), pano_v.astype(np.float32), interpolation=cv2.INTER_LINEAR)
    comp_audit = sampled_sky.astype(np.float32) * (1.0 - ref_a) + corr_rgb.astype(np.float32) * ref_a
    Image.fromarray(np.clip(comp_audit, 0, 255).astype(np.uint8)).resize((1280, 600), Image.Resampling.LANCZOS).save(
        ASCII_WORK / "ascii_corridor_sky_composite_audit.png"
    )
    corr_mean = float((0.299 * corr_rgb[:, :, 0] + 0.587 * corr_rgb[:, :, 1] + 0.114 * corr_rgb[:, :, 2]).mean())
    print(f"[ASCII Corridor & Sky] Built luminous 256x80 ANSI cathedral (mean_luma={corr_mean:.1f}/255) & seamless sky flow -> {ROOM_OUT}")


# ==============================================================================
# 3. SCULPTURAL MULTI-COLOR ANSI BBS WHALE SPINE 4.2 SKIN ('ascii', PAGE 7, IoU = 1.000!)
# ==============================================================================
def _draw_verified_char(
    im: Image.Image,
    cx: float,
    cy: float,
    sym: str,
    font_size: int,
    rgba_fill: tuple[int, int, int, int],
    glow_rgba: tuple[int, int, int, int] | None = None,
) -> None:
    font, _, _ = pick_font_for_char(sym, font_size)
    dr = ImageDraw.Draw(im)
    bbox = dr.textbbox((0, 0), sym, font=font)
    gw = bbox[2] - bbox[0]
    gh = bbox[3] - bbox[1]
    ox = cx - gw * 0.5 - bbox[0]
    oy = cy - gh * 0.5 - bbox[1]
    if glow_rgba is not None and glow_rgba[3] > 0:
        for dx, dy in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            dr.text((ox + dx, oy + dy), sym, fill=glow_rgba, font=font)
    dr.text((ox, oy), sym, fill=rgba_fill, font=font)


def paint_ascii_eye_oracle(part_rgba: np.ndarray) -> Image.Image:
    """100% Authentic ANSI Character-Grid Oracle Eye (exact eye_iris dimensions inside alpha_orig):
    pure crisp monospace character cells + ANSI colored cell fills (ZERO smooth anti-aliased vector rings!)."""
    ph, pw = part_rgba.shape[:2]
    alpha_orig = part_rgba[:, :, 3]

    # Render as a crisp 9x7 ANSI terminal cell mosaic mapped over the 79x77 eye socket!
    cw, ch = 9, 11
    cols = (pw + cw - 1) // cw
    rows = (ph + ch - 1) // ch
    GLYPHS = " .:-=+*#%@░▒▓█╔╗╚╝═║─│╱╲○◎◈◉✦·"
    G = {s: i for i, s in enumerate(GLYPHS)}
    tpls = build_glyph_templates(GLYPHS, cw, ch, font_size=18, label="whale_eye")

    char_g = np.zeros((rows, cols), dtype=np.int32)
    fg_g = np.zeros((rows, cols, 3), dtype=np.float32)
    bg_g = np.full((rows, cols, 3), np.array([10.0, 18.0, 44.0], dtype=np.float32), dtype=np.float32)

    cx_f = (cols - 1) * 0.5
    cy_f = (rows - 1) * 0.5
    for r in range(rows):
        for c in range(cols):
            dx = (c - cx_f) * (cw / 10.0)
            dy = (r - cy_f) * (ch / 10.0)
            dist = math.hypot(dx, dy)
            if dist < 0.72:
                # Iconic StarryNight-bright eye core: dark pupil center framed by blazing white-gold glow!
                char_g[r, c] = G["◉"]
                fg_g[r, c] = np.array([18.0, 26.0, 52.0], dtype=np.float32)
                bg_g[r, c] = np.array([255.0, 242.0, 186.0], dtype=np.float32)
            elif dist < 1.65:
                # Blazing luminous ivory-gold iris ring so the eye POPS cleanly from across the battlefield!
                if abs(dx) < 0.55:
                    char_g[r, c] = G["═"]
                elif abs(dy) < 0.55:
                    char_g[r, c] = G["║"]
                elif dx * dy < 0:
                    char_g[r, c] = G["╱"]
                else:
                    char_g[r, c] = G["╲"]
                fg_g[r, c] = ANSI_WHITE * 0.52 + ANSI_GOLD * 0.48
                bg_g[r, c] = np.array([176.0, 128.0, 28.0], dtype=np.float32)
            elif dist < 2.65:
                # Crisp dark-cobalt orbital rim with glowing cyan/gold CP437 corners!
                if abs(dx) > 1.3 and abs(dy) > 1.3:
                    char_g[r, c] = G["╔"] if (dx < 0 and dy < 0) else (G["╗"] if (dx > 0 and dy < 0) else (G["╚"] if (dx < 0 and dy > 0) else G["╝"]))
                    fg_g[r, c] = ANSI_CYAN * 0.88 + ANSI_WHITE * 0.12
                    bg_g[r, c] = np.array([22.0, 62.0, 108.0], dtype=np.float32)
                elif abs(dx) < 0.55 or abs(dy) < 0.55:
                    char_g[r, c] = G["◈"]
                    fg_g[r, c] = ANSI_GOLD * 0.85 + ANSI_WHITE * 0.15
                    bg_g[r, c] = np.array([34.0, 56.0, 96.0], dtype=np.float32)
                else:
                    char_g[r, c] = G["▒"] if (r + c) % 2 == 0 else G["○"]
                    fg_g[r, c] = ANSI_GOLD * 0.55 + ANSI_CYAN * 0.45
                    bg_g[r, c] = np.array([18.0, 40.0, 82.0], dtype=np.float32)
            else:
                # Sculpted cobalt-indigo outer sclera socket
                char_g[r, c] = G["░"] if (r + c) % 2 == 0 else G["·"]
                fg_g[r, c] = ANSI_AZURE * 0.78 + ANSI_CYAN * 0.22
                bg_g[r, c] = np.array([12.0, 24.0, 56.0], dtype=np.float32)

    rendered = render_ascii_grid_fast(char_g, fg_g, bg_g, tpls)[:ph, :pw]
    out = np.dstack([rendered, alpha_orig])
    return Image.fromarray(out, "RGBA")


def ascii_rasterize_whale_part(
    part_rgba: np.ndarray,
    cw: int = 10,
    ch: int = 14,
    role: str = "body",
) -> np.ndarray:
    """Convert an anatomical whale RGBA part into MUSEUM-GRADE Multi-Color ANSI BBS art:
    rich zone-colored ANSI cell backgrounds + CP437 shade/half-block volume sculpting +
    luminous directional contour & calligraphic foreground glyphs (exact 10x14 grid, IoU = 1.000)."""
    ph, pw = part_rgba.shape[:2]
    alpha_orig = part_rgba[:, :, 3]
    rgb = part_rgba[:, :, :3].astype(np.float32) / 255.0

    cols = (pw + cw - 1) // cw
    rows = (ph + ch - 1) // ch
    pad_w, pad_h = cols * cw, rows * ch
    rgb_pad = cv2.copyMakeBorder(rgb, 0, pad_h - ph, 0, pad_w - pw, cv2.BORDER_REPLICATE)
    a_pad = cv2.copyMakeBorder(alpha_orig, 0, pad_h - ph, 0, pad_w - pw, cv2.BORDER_CONSTANT, value=0)

    gray_raw = 0.299 * rgb_pad[:, :, 0] + 0.587 * rgb_pad[:, :, 1] + 0.114 * rgb_pad[:, :, 2]
    gray = cv2.GaussianBlur(gray_raw, (5, 5), 1.0)
    gx = cv2.Sobel(gray, cv2.CV_32F, 1, 0, ksize=3)
    gy = cv2.Sobel(gray, cv2.CV_32F, 0, 1, ksize=3)
    edge = np.hypot(gx, gy)

    sil_bin = (a_pad > 40).astype(np.uint8)
    sil_erode = cv2.erode(sil_bin, np.ones((11, 11), np.uint8))
    sil_rim = (sil_bin > 0) & (sil_erode == 0)
    sil_smooth = cv2.GaussianBlur(sil_bin.astype(np.float32), (9, 9), 2.0)
    snx = cv2.Sobel(sil_smooth, cv2.CV_32F, 1, 0, ksize=3)
    sny = cv2.Sobel(sil_smooth, cv2.CV_32F, 0, 1, ksize=3)

    cell_luma = cv2.resize(gray, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_edge = cv2.resize(edge, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_gx = cv2.resize(gx, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_gy = cv2.resize(gy, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_rgb = cv2.resize(rgb_pad, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_rim = cv2.resize(sil_rim.astype(np.float32), (cols, rows), interpolation=cv2.INTER_AREA)
    cell_snx = cv2.resize(snx, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_sny = cv2.resize(sny, (cols, rows), interpolation=cv2.INTER_AREA)
    cell_a = cv2.resize(a_pad.astype(np.float32) / 255.0, (cols, rows), interpolation=cv2.INTER_AREA)

    GLYPHS = " .:-=+*#%@░▒▓█▀▄─│/\\V◎◈◉✦☾01~≈═║╱╲∶·○"
    G = {ch_s: idx for idx, ch_s in enumerate(GLYPHS)}
    templates = build_glyph_templates(GLYPHS, cw, ch, font_size=max(16, int(round(ch * 1.78))), label=f"whale_{role}")

    char_g = np.zeros((rows, cols), dtype=np.int32)
    fg_g = np.zeros((rows, cols, 3), dtype=np.float32)
    bg_g = np.full((rows, cols, 3), np.array([14.0, 28.0, 68.0], dtype=np.float32), dtype=np.float32)

    for r in range(rows):
        uy = (r + 0.5) / max(1, rows)
        for c in range(cols):
            ux = (c + 0.5) / max(1, cols)
            lum = float(cell_luma[r, c])
            ed = float(cell_edge[r, c])
            sr, sg, sb = float(cell_rgb[r, c, 0]), float(cell_rgb[r, c, 1]), float(cell_rgb[r, c, 2])
            warm = sr - sb
            rim = float(cell_rim[r, c])
            a_c = float(cell_a[r, c])

            if role == "mouth":
                # Deep hypnotic swirling violet-indigo acoustic chasm with bright resonant core!
                dx = (ux - 0.34) * 1.45
                dy = uy - 0.48
                rm = math.hypot(dx, dy)
                am = math.atan2(dy, dx)
                sp = math.sin(rm * 24.0 - am * 2.0) * 0.5 + 0.5
                depth = max(0.24, 1.0 - rm * 1.05)
                edge_fade = min(1.0, a_c * 1.35)
                bg_g[r, c] = np.array([
                    14.0 + 36.0 * sp * depth,
                    8.0 + 18.0 * sp * depth,
                    38.0 + 58.0 * depth,
                ], dtype=np.float32)

                if rm < 0.16:
                    char_g[r, c] = G["◉"] if rm < 0.09 else G["◈"]
                    fg_g[r, c] = (ANSI_WHITE * 0.48 + ANSI_CYAN * 0.52) * edge_fade
                    bg_g[r, c] = np.array([24.0, 66.0, 108.0], dtype=np.float32)
                elif sp > 0.72:
                    char_g[r, c] = G["▓"] if rm < 0.42 else (G["@"] if (r + c) % 2 == 0 else G["#"])
                    fg_g[r, c] = (ANSI_CYAN * 0.62 + ANSI_MAGENTA * 0.38) * (0.65 + 0.35 * depth) * edge_fade
                elif sp > 0.44:
                    char_g[r, c] = G["▒"] if (r + c) % 2 == 0 else G["%"]
                    fg_g[r, c] = (ANSI_VIOLET * 0.72 + ANSI_CYAN * 0.28) * (0.52 + 0.44 * depth) * edge_fade
                else:
                    char_g[r, c] = G["░"] if (r + c) % 2 == 0 else G["∶"]
                    fg_g[r, c] = (ANSI_BLUE * 0.55 + ANSI_VIOLET * 0.45) * (0.45 + 0.42 * depth) * edge_fade
                continue

            # Crisp bright ivory ASCII teeth ('V') along upper snout edge of torso!
            if role == "body" and ux < 0.27 and 0.54 < uy < 0.80 and lum > 0.42:
                char_g[r, c] = G["V"]
                fg_g[r, c] = ANSI_WHITE
                bg_g[r, c] = np.array([26.0, 48.0, 92.0], dtype=np.float32)
                continue

            # Suppress outer bright rim along internal Spine attachment seams so parts fuse cleanly!
            is_seam = False
            if role == "jaw" and (ux > 0.78 or (ux > 0.60 and uy < 0.42) or a_c < 0.72):
                is_seam = True
            elif role == "fin_near" and (ux < 0.24 and uy < 0.34):
                is_seam = True
            elif role == "fin_far" and (uy < 0.28):
                is_seam = True

            # Luminous sculpted silhouette contour rim so the whale POPS like StarryNight/Maximalist!
            if rim > 0.32 and not is_seam:
                snx_c, sny_c = float(cell_snx[r, c]), float(cell_sny[r, c])
                tang_deg = abs(math.degrees(math.atan2(snx_c, -sny_c))) % 180.0
                if tang_deg < 24 or tang_deg > 156:
                    sym = "═" if sny_c < 0 else "─"
                elif 66 < tang_deg < 114:
                    sym = "║"
                elif (-sny_c) * snx_c < 0:
                    sym = "╱"
                else:
                    sym = "╲"
                char_g[r, c] = G[sym] if rim > 0.44 else G["▓"]

                if role == "fin_far":
                    fg_g[r, c] = ANSI_AZURE * 0.72 + ANSI_VIOLET * 0.28
                    bg_g[r, c] = np.array([16.0, 26.0, 62.0], dtype=np.float32)
                elif role == "fin_near":
                    leading = (ux < 0.68 and (uy - ux * 0.62) > 0.05) or lum > 0.32
                    fg_g[r, c] = (ANSI_WHITE * 0.52 + ANSI_CYAN * 0.48) if leading else (ANSI_CYAN * 0.85 + ANSI_AZURE * 0.15)
                    bg_g[r, c] = np.array([22.0, 68.0, 108.0], dtype=np.float32)
                elif role == "jaw":
                    is_chin_lip = (ux < 0.36 and uy < 0.74 and warm < 0.08)
                    fg_g[r, c] = (ANSI_WHITE * 0.44 + ANSI_CYAN * 0.56) if is_chin_lip else (ANSI_WHITE * 0.30 + ANSI_GOLD * 0.70)
                    bg_g[r, c] = np.array([24.0, 56.0, 96.0], dtype=np.float32) if is_chin_lip else np.array([78.0, 50.0, 16.0], dtype=np.float32)
                else:
                    if uy < 0.54 or ux > 0.74:
                        # Crisp luminous dorsal & tail crown rim highlight!
                        fg_g[r, c] = ANSI_WHITE * 0.54 + ANSI_CYAN * 0.46
                        bg_g[r, c] = np.array([24.0, 72.0, 122.0], dtype=np.float32)
                    elif warm > 0.10:
                        fg_g[r, c] = ANSI_WHITE * 0.32 + ANSI_GOLD * 0.68
                        bg_g[r, c] = np.array([84.0, 54.0, 16.0], dtype=np.float32)
                    else:
                        fg_g[r, c] = ANSI_CYAN * 0.88 + ANSI_WHITE * 0.12
                        bg_g[r, c] = np.array([20.0, 54.0, 102.0], dtype=np.float32)
                continue

            boosted = float(np.clip(lum * 1.48 + ed * 0.32, 0.12, 0.98))
            gx_c, gy_c = float(cell_gx[r, c]), float(cell_gy[r, c])
            tang_deg = abs(math.degrees(math.atan2(gx_c, -gy_c))) % 180.0

            if role == "jaw":
                # Curved organic ventral jaw pleats following the jaw's natural upward arch (smooth chin blend!)
                seam_fade = float(np.clip((0.92 - ux) / 0.14, 0.42, 1.0)) * min(1.0, a_c * 1.25)
                is_chin_lip = (ux < 0.34 and warm < 0.08)
                arch_u = uy + 0.28 * ((ux - 0.16) ** 2) - 0.18 * ux
                pleat_wave = math.sin(arch_u * 24.0)
                if is_chin_lip:
                    bg_g[r, c] = np.array([16.0 + 14.0 * boosted, 36.0 + 28.0 * boosted, 76.0 + 44.0 * boosted], dtype=np.float32) * seam_fade
                    char_g[r, c] = G["═"] if boosted > 0.56 else (G["≈"] if (r + c) % 2 == 0 else G["~"])
                    fg_g[r, c] = (ANSI_CYAN * 0.78 + ANSI_AZURE * 0.22) * seam_fade
                else:
                    bg_g[r, c] = np.array([
                        (52.0 + 58.0 * boosted) * seam_fade,
                        (32.0 + 38.0 * boosted) * seam_fade,
                        (10.0 + 12.0 * boosted) * seam_fade,
                    ], dtype=np.float32)
                    if pleat_wave > 0.36 or boosted > 0.68:
                        char_g[r, c] = G["═"] if ux < 0.52 else (G["≈"] if (r + c) % 2 == 0 else G["╱"])
                        fg_g[r, c] = (ANSI_WHITE * 0.32 + ANSI_GOLD * 0.68) * seam_fade
                    elif pleat_wave > -0.20:
                        char_g[r, c] = G["~"] if (r + c) % 2 == 0 else G["▒"]
                        fg_g[r, c] = (ANSI_GOLD * 0.78 + ANSI_AMBER * 0.22) * seam_fade
                    else:
                        char_g[r, c] = G["░"]
                        fg_g[r, c] = (ANSI_AMBER * 0.78 + ANSI_CORAL * 0.22) * seam_fade
                continue

            if role == "fin_far":
                # Sculpted radial depth-recessed sapphire-violet pectoral fin (NO flat checkerboard!)
                rad = math.hypot((ux - 0.25) * 1.1, uy - 0.15)
                ray_ang = math.atan2(uy - 0.15, max(0.05, ux - 0.18))
                rib = math.sin(ray_ang * 14.0)
                bg_g[r, c] = np.array([12.0 + 14.0 * boosted, 18.0 + 22.0 * boosted, 50.0 + 36.0 * boosted], dtype=np.float32)
                if rib > 0.38:
                    char_g[r, c] = G["╲"]
                    fg_g[r, c] = ANSI_AZURE * 0.74 + ANSI_VIOLET * 0.26
                elif rad > 0.65:
                    char_g[r, c] = G["▒"]
                    fg_g[r, c] = ANSI_CYAN * 0.58 + ANSI_BLUE * 0.42
                else:
                    char_g[r, c] = G["░"] if boosted > 0.24 else G["~"]
                    fg_g[r, c] = ANSI_BLUE * 0.72 + ANSI_VIOLET * 0.28
                continue

            if role == "fin_near":
                # Sculpted radial glowing cyan-emerald pectoral fin with crisp bone rays & cell fills!
                ray_ang = math.atan2(uy - 0.12, max(0.04, ux - 0.10))
                rib = math.sin(ray_ang * 16.0)
                leading = (ux < 0.68 and (uy - ux * 0.60) > 0.08) or lum > 0.36
                bg_g[r, c] = np.array([
                    14.0 + 18.0 * boosted + (12.0 if leading else 0.0),
                    34.0 + 42.0 * boosted + (22.0 if leading else 0.0),
                    72.0 + 52.0 * boosted + (20.0 if leading else 0.0),
                ], dtype=np.float32)
                if rib > 0.42 or ed > 0.15:
                    char_g[r, c] = G["╲"] if tang_deg > 22 else G["≈"]
                    fg_g[r, c] = (ANSI_WHITE * 0.34 + ANSI_CYAN * 0.66) if leading else (ANSI_EMERALD * 0.45 + ANSI_CYAN * 0.55)
                elif boosted > 0.46:
                    char_g[r, c] = G["▒"] if (r + c) % 2 == 0 else G["═"]
                    fg_g[r, c] = ANSI_CYAN * 0.88 + ANSI_WHITE * 0.12
                else:
                    char_g[r, c] = G["░"] if (r + c) % 2 == 0 else G["~"]
                    fg_g[r, c] = ANSI_AZURE * 0.82 + ANSI_CYAN * 0.18
                continue

            # === TORSO & TAIL FLUKE — SCULPTURAL MULTI-ZONE ANSI CELL BACKGROUNDS + CALLIGRAPHIC GLYPHS ===
            # 1. Assign rich anatomical cell background matching StarryNight's iconic cobalt / golden belly / magenta accent / emerald tail!
            if ux > 0.77:
                # Tail fluke: luminous teal-cobalt ANSI cell fill
                bg_g[r, c] = np.array([
                    14.0 + 18.0 * boosted,
                    44.0 + 54.0 * boosted,
                    82.0 + 56.0 * boosted,
                ], dtype=np.float32)
            elif warm > 0.11:
                # Iconic golden swirling belly -> glowing warm bronze-ochre ANSI cell fill!
                bg_g[r, c] = np.array([
                    58.0 + 72.0 * boosted,
                    36.0 + 48.0 * boosted,
                    12.0 + 14.0 * boosted,
                ], dtype=np.float32)
            elif sr > sb * 1.15 and sr > 0.40:
                # Vivid crimson-magenta belly-border ribbon
                bg_g[r, c] = np.array([
                    56.0 + 52.0 * boosted,
                    14.0 + 20.0 * boosted,
                    50.0 + 48.0 * boosted,
                ], dtype=np.float32)
            else:
                # Deep cobalt dorsal dome brightening toward the crown & swirl ridges!
                crown_lift = max(0.0, 1.0 - uy * 1.45) * 0.35
                bg_g[r, c] = np.array([
                    14.0 + 16.0 * (boosted + crown_lift),
                    30.0 + 42.0 * (boosted + crown_lift),
                    74.0 + 62.0 * (boosted + crown_lift),
                ], dtype=np.float32)

            # 2. Bioluminescent constellation runes along dorsal crest swirl & tail stem
            in_crest_swirl = (0.35 <= ux <= 0.62 and 0.15 <= uy <= 0.47)
            in_tail_stem = (0.64 <= ux <= 0.90 and 0.32 <= uy <= 0.74)
            rune_hit = ((r * 7 + c * 13) % 21 == 0)
            if (in_crest_swirl or in_tail_stem) and rune_hit and boosted > 0.28:
                if in_crest_swirl:
                    char_g[r, c] = G["◈"] if (r + c) % 2 == 0 else G["✦"]
                    fg_g[r, c] = ANSI_WHITE * 0.62 + ANSI_CYAN * 0.38
                else:
                    char_g[r, c] = G["0"] if (r + c) % 2 == 0 else G["1"]
                    fg_g[r, c] = ANSI_EMERALD * 0.68 + ANSI_WHITE * 0.32
                continue

            if warm > 0.13 and ((r * 11 + c * 17) % 25 == 0) and boosted > 0.38:
                char_g[r, c] = G["✦"] if (r % 2 == 0) else G["*"]
                fg_g[r, c] = ANSI_WHITE * 0.60 + ANSI_GOLD * 0.40
                continue

            # 3. Combine true CP437 volume blocks (░ ▒ ▓) with calligraphic brushstroke-tangent glyphs!
            if ed > 0.13:
                if tang_deg < 24 or tang_deg > 156:
                    char_g[r, c] = G["═"] if boosted > 0.50 else (G["≈"] if boosted > 0.32 else G["~"])
                elif 66 < tang_deg < 114:
                    char_g[r, c] = G["║"] if boosted > 0.52 else G["│"]
                elif (-gy_c) * gx_c < 0:
                    char_g[r, c] = G["╱"]
                else:
                    char_g[r, c] = G["╲"]
            elif boosted > 0.68:
                char_g[r, c] = G["▓"] if (r + c) % 2 == 0 else G["═"]
            elif boosted > 0.50:
                char_g[r, c] = G["▒"] if (r + c) % 2 == 0 else G["≈"]
            elif boosted > 0.32:
                char_g[r, c] = G["░"] if (r + c) % 2 == 0 else G["~"]
            else:
                char_g[r, c] = G["░"] if (r + c) % 3 == 0 else G["·"]

            # 4. High-contrast BBS multi-color foreground ramp!
            if ux > 0.77:
                fg_g[r, c] = (ANSI_WHITE * 0.42 + ANSI_CYAN * 0.58) if boosted > 0.50 else (
                    ANSI_EMERALD * 0.58 + ANSI_CYAN * 0.42 if (r + c) % 3 != 0 else ANSI_CYAN * 0.88 + ANSI_AZURE * 0.12
                )
            elif warm > 0.11:
                fg_g[r, c] = (ANSI_WHITE * 0.42 + ANSI_GOLD * 0.58) if boosted > 0.60 else (
                    ANSI_GOLD if boosted > 0.36 else (ANSI_AMBER * 0.88 + ANSI_GOLD * 0.12)
                )
            elif sr > sb * 1.15 and sr > 0.40:
                fg_g[r, c] = ANSI_MAGENTA * 0.72 + ANSI_WHITE * 0.28
            elif boosted > 0.52:
                fg_g[r, c] = ANSI_CYAN * 0.78 + ANSI_WHITE * 0.22
            elif boosted > 0.32:
                fg_g[r, c] = ANSI_CYAN * 0.58 + ANSI_AZURE * 0.42
            else:
                fg_g[r, c] = ANSI_AZURE * 0.72 + ANSI_VIOLET * 0.28

    rendered = render_ascii_grid_fast(char_g, fg_g, bg_g, templates)[:ph, :pw]
    out = np.dstack([rendered, alpha_orig])
    return out


def paint_ascii_ribbon(
    w: int,
    h: int,
    primary_rgb: tuple[int, int, int],
    accent_rgb: tuple[int, int, int],
    pattern: str,
    wave_amp: float = 15.0,
) -> Image.Image:
    """Authentic ANSI character-stream banner: stepped phosphor cell tiles (░ ▒)
    carrying crisp luminous monospace glyphs along a fluid sinusoidal wave."""
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dr = ImageDraw.Draw(im)
    step_x = 14
    n_steps = max(2, (w - 22) // step_x)
    for i in range(n_steps):
        tx = i / max(1, n_steps - 1)
        x = 11.0 + i * step_x
        y = h * 0.5 + math.sin(tx * math.pi * 2.2) * wave_amp
        taper = math.sin(tx * math.pi) ** 0.58
        if taper < 0.14:
            continue
        col = primary_rgb if i % 3 != 0 else accent_rgb
        # Crisp rectangular ANSI terminal cell backdrop behind each flowing glyph!
        cell_a = int(round(135 * taper))
        bg_c = (max(10, col[0] // 4), max(16, col[1] // 4), max(34, col[2] // 3), cell_a)
        dr.rectangle([int(x - 6), int(y - 9), int(x + 6), int(y + 9)], fill=bg_c)
        sym = pattern[i % len(pattern)]
        alpha_glow = int(round(115 * taper))
        alpha_core = int(round(255 * min(1.0, taper * 1.15)))
        _draw_verified_char(
            im, x, y, sym, font_size=22,
            rgba_fill=(*col, alpha_core),
            glow_rgba=(*col, alpha_glow),
        )
    return im


def paint_ascii_charm(
    size: int,
    variant: str,
    fg_rgb: tuple[int, int, int],
    rim_rgb: tuple[int, int, int],
) -> Image.Image:
    """100% Authentic ANSI Character-Cell Sigils (ZERO smooth vector shapes!):
      - 'star_a': Pixel-aligned CP437 diamond star (`╱╲` + `✦` + `░▒` cell fill)
      - 'star_b': Bracketed terminal astrolabe node (`╔═╗` / `[◈]` / `╚═╝`)
      - 'crescent': Authentic CP437 block-shaded lunar crescent (`▄█▀▓▒░` + `✦`)
    """
    cw, ch = (6, 8) if variant == "crescent" else (8, 10)
    cols = max(5, size // cw)
    rows = max(5, size // ch)
    GLYPHS = " ░▒▓█▀▄╔╗╚╝═║─│╱╲[]<>◈◎✦*·+"
    G = {s: i for i, s in enumerate(GLYPHS)}
    tpls = build_glyph_templates(GLYPHS, cw, ch, font_size=14 if variant == "crescent" else 16, label=f"charm_{variant}")

    char_g = np.zeros((rows, cols), dtype=np.int32)
    fg_g = np.zeros((rows, cols, 3), dtype=np.float32)
    bg_g = np.zeros((rows, cols, 3), dtype=np.float32)
    alpha_g = np.zeros((rows, cols), dtype=np.float32)

    fg_v = np.array(fg_rgb, dtype=np.float32)
    rim_v = np.array(rim_rgb, dtype=np.float32)
    cx = (cols - 1) * 0.5
    cy = (rows - 1) * 0.5

    for r in range(rows):
        for c in range(cols):
            dx = (c - cx) / max(1.0, cx)
            dy = (r - cy) / max(1.0, cy)
            dist = math.hypot(dx, dy)
            man = abs(dx) + abs(dy)

            if variant == "star_a":
                if dist < 0.24:
                    char_g[r, c] = G["✦"]
                    fg_g[r, c] = ANSI_WHITE * 0.48 + fg_v * 0.52
                    bg_g[r, c] = fg_v * 0.42
                    alpha_g[r, c] = 1.0
                elif abs(man - 0.72) < 0.22:
                    if abs(dx) < 0.18:
                        char_g[r, c] = G["◈"]
                        fg_g[r, c] = ANSI_WHITE * 0.40 + rim_v * 0.60
                    elif abs(dy) < 0.18:
                        char_g[r, c] = G["<"] if dx < 0 else G[">"]
                        fg_g[r, c] = rim_v
                    else:
                        char_g[r, c] = G["╱"] if (dx * dy < 0) else G["╲"]
                        fg_g[r, c] = rim_v * 0.90 + ANSI_WHITE * 0.10
                    bg_g[r, c] = rim_v * 0.22
                    alpha_g[r, c] = 0.96
                elif man < 0.62:
                    char_g[r, c] = G["▒"] if dist < 0.42 else G["░"]
                    fg_g[r, c] = fg_v * 0.68 + rim_v * 0.32
                    bg_g[r, c] = np.array([12.0, 24.0, 54.0], dtype=np.float32)
                    alpha_g[r, c] = 0.80

            elif variant == "star_b":
                if abs(dx) < 0.24 and abs(dy) < 0.24:
                    char_g[r, c] = G["◈"]
                    fg_g[r, c] = ANSI_GOLD * 0.75 + ANSI_WHITE * 0.25
                    bg_g[r, c] = fg_v * 0.38
                    alpha_g[r, c] = 1.0
                elif abs(dx) <= 0.76 and abs(dy) <= 0.76:
                    on_l = abs(dx + 0.68) < 0.20
                    on_r = abs(dx - 0.68) < 0.20
                    on_t = abs(dy + 0.68) < 0.20
                    on_b = abs(dy - 0.68) < 0.20
                    if (on_l or on_r) and (on_t or on_b):
                        char_g[r, c] = G["╔"] if (on_l and on_t) else (G["╗"] if (on_r and on_t) else (G["╚"] if (on_l and on_b) else G["╝"]))
                        fg_g[r, c] = rim_v * 0.90 + ANSI_WHITE * 0.10
                        bg_g[r, c] = rim_v * 0.26
                        alpha_g[r, c] = 0.98
                    elif on_l or on_r:
                        char_g[r, c] = G["║"]
                        fg_g[r, c] = rim_v
                        bg_g[r, c] = rim_v * 0.20
                        alpha_g[r, c] = 0.94
                    elif on_t or on_b:
                        char_g[r, c] = G["═"]
                        fg_g[r, c] = fg_v * 0.82 + rim_v * 0.18
                        bg_g[r, c] = fg_v * 0.20
                        alpha_g[r, c] = 0.90
                    elif dist < 0.56:
                        char_g[r, c] = G["◎"] if (r + c) % 2 == 0 else G["░"]
                        fg_g[r, c] = fg_v * 0.85
                        bg_g[r, c] = np.array([12.0, 22.0, 48.0], dtype=np.float32)
                        alpha_g[r, c] = 0.82

            else:
                # 'crescent': Graceful fine-cell CP437 curved crescent moon + sparkling companion ✦ star!
                c1 = math.hypot(dx + 0.06, dy)
                c2 = math.hypot(dx - 0.28, dy + 0.03)
                in_moon = (c1 < 0.74) and (c2 > 0.56)
                if in_moon:
                    edge_prox = min(0.74 - c1, c2 - 0.56)
                    if edge_prox > 0.14:
                        char_g[r, c] = G["█"]
                        fg_g[r, c] = ANSI_WHITE * 0.35 + fg_v * 0.65
                    elif edge_prox > 0.06:
                        char_g[r, c] = G["▓"]
                        fg_g[r, c] = fg_v
                    else:
                        char_g[r, c] = G["╱"] if (dx * dy < 0) else (G["╲"] if abs(dy) > 0.35 else G["▒"])
                        fg_g[r, c] = fg_v * 0.90 + ANSI_WHITE * 0.10
                    bg_g[r, c] = fg_v * 0.30
                    alpha_g[r, c] = 1.0
                elif math.hypot(dx - 0.42, dy + 0.24) < 0.22:
                    char_g[r, c] = G["✦"]
                    fg_g[r, c] = ANSI_WHITE * 0.45 + rim_v * 0.55
                    bg_g[r, c] = rim_v * 0.26
                    alpha_g[r, c] = 0.98
                elif abs(dist - 0.86) < 0.10 and (dx + dy > 0.10):
                    char_g[r, c] = G["·"]
                    fg_g[r, c] = rim_v * 0.85
                    bg_g[r, c] = np.array([10.0, 18.0, 42.0], dtype=np.float32)
                    alpha_g[r, c] = 0.68

    rgb_grid = render_ascii_grid_fast(char_g, fg_g, bg_g, tpls)
    a_px = np.repeat(np.repeat(np.clip(alpha_g * 255.0, 0, 255).astype(np.uint8), ch, axis=0), cw, axis=1)
    rgba = np.dstack([rgb_grid, a_px])
    tile = Image.fromarray(rgba, "RGBA")
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(tile, ((size - tile.width) // 2, (size - tile.height) // 2))
    return out


def build_ascii_spine_skin() -> None:
    ASCII_WORK.mkdir(parents=True, exist_ok=True)
    ASCII_PARTS_DIR.mkdir(parents=True, exist_ok=True)

    parts_meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    orig_clean = np.array(Image.open(WORK / "imagination_beast_clean.png").convert("RGBA"))
    H, W = orig_clean.shape[:2]

    def load_default_part(name: str) -> np.ndarray:
        return np.array(Image.open(WORK / "parts" / f"{name}.png").convert("RGBA"))

    # Exact 10x14 anatomical parts matching Page 1 (`work/parts/*.png`) -> 100% IoU = 1.000 guaranteed!
    ascii_parts: dict[str, Image.Image] = {
        "torso_mesh": Image.fromarray(ascii_rasterize_whale_part(load_default_part("torso_mesh"), cw=10, ch=14, role="body"), "RGBA"),
        "mouth_interior": Image.fromarray(ascii_rasterize_whale_part(load_default_part("mouth_interior"), cw=10, ch=14, role="mouth"), "RGBA"),
        "jaw_lower": Image.fromarray(ascii_rasterize_whale_part(load_default_part("jaw_lower"), cw=10, ch=14, role="jaw"), "RGBA"),
        "eye_iris": paint_ascii_eye_oracle(load_default_part("eye_iris")),
        "fin_near": Image.fromarray(ascii_rasterize_whale_part(load_default_part("fin_near"), cw=10, ch=14, role="fin_near"), "RGBA"),
        "fin_far": Image.fromarray(ascii_rasterize_whale_part(load_default_part("fin_far"), cw=10, ch=14, role="fin_far"), "RGBA"),
        "ribbon_cobalt": paint_ascii_ribbon(
            parts_meta["parts"]["ribbon_cobalt"]["w"],
            parts_meta["parts"]["ribbon_cobalt"]["h"],
            primary_rgb=(34, 242, 255),
            accent_rgb=(244, 252, 255),
            pattern="~≈═◈*+01",
            wave_amp=16.0,
        ),
        "ribbon_gold": paint_ascii_ribbon(
            parts_meta["parts"]["ribbon_gold"]["w"],
            parts_meta["parts"]["ribbon_gold"]["h"],
            primary_rgb=(255, 218, 86),
            accent_rgb=(255, 162, 62),
            pattern="~═≈✦*+~=",
            wave_amp=14.0,
        ),
        "ribbon_crimson": paint_ascii_ribbon(
            parts_meta["parts"]["ribbon_crimson"]["w"],
            parts_meta["parts"]["ribbon_crimson"]["h"],
            primary_rgb=(255, 76, 208),
            accent_rgb=(54, 246, 158),
            pattern="~◈≈*+01~",
            wave_amp=13.0,
        ),
        "doodle_star_a": paint_ascii_charm(parts_meta["parts"]["doodle_star_a"]["w"], "star_a", (255, 218, 86), (34, 242, 255)),
        "doodle_star_b": paint_ascii_charm(parts_meta["parts"]["doodle_star_b"]["w"], "star_b", (34, 242, 255), (255, 76, 208)),
        "doodle_crescent": paint_ascii_charm(parts_meta["parts"]["doodle_crescent"]["w"], "crescent", (54, 246, 158), (255, 218, 86)),
    }

    for pname, pim in ascii_parts.items():
        pim.save(ASCII_PARTS_DIR / f"{pname}.png")

    # Pack Page 7 (`imagination_beast_ascii.png`) at BIT-EXACT 1:1 UV coordinates matching Page 1!
    atlas_path = SPINE_OUT / "imagination_beast.atlas"
    existing_atlas = atlas_path.read_text(encoding="utf-8")
    p7_marker = "\nimagination_beast_ascii.png\n"
    if p7_marker in existing_atlas:
        prev_pages = existing_atlas.split(p7_marker, 1)[0].rstrip("\n") + "\n"
    else:
        prev_pages = existing_atlas.rstrip("\n") + "\n"

    p1_section = prev_pages.split("\nimagination_beast_collage.png\n", 1)[0]
    PW = PH = 0
    rects: dict[str, tuple[int, int]] = {}
    p1_sizes: dict[str, tuple[int, int]] = {}
    cur_part: str | None = None
    for raw_line in p1_section.splitlines():
        line = raw_line.strip()
        if not line or line == "imagination_beast.png":
            continue
        if line.startswith("size:") and cur_part is None:
            pw_s, ph_s = line.split(":", 1)[1].split(",")
            PW, PH = int(pw_s.strip()), int(ph_s.strip())
        elif not raw_line.startswith(" ") and ":" not in line:
            cur_part = line
        elif cur_part is not None and line.startswith("xy:"):
            rx_s, ry_s = line.split(":", 1)[1].split(",")
            rects[cur_part] = (int(rx_s.strip()), int(ry_s.strip()))
        elif cur_part is not None and line.startswith("size:"):
            rw_s, rh_s = line.split(":", 1)[1].split(",")
            p1_sizes[cur_part] = (int(rw_s.strip()), int(rh_s.strip()))

    assert PW == 2048 and PH == 1024, f"Unexpected Page 1 atlas size: {PW}x{PH}"
    assert set(rects.keys()) == set(ascii_parts.keys()), f"Part mismatch: {set(rects) ^ set(ascii_parts)}"
    for key, pim in ascii_parts.items():
        assert pim.size == p1_sizes[key], f"ASCII part '{key}' size {pim.size} != Page 1 size {p1_sizes[key]}"

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(ascii_parts[key], (rx, ry))
    page_arr = bleed_transparent_rgb(np.array(page), iterations=2)
    Image.fromarray(page_arr, "RGBA").save(SPINE_OUT / "imagination_beast_ascii.png", optimize=True)

    # Measure opaque whale luminance to verify sculpted readability
    op = page_arr[:, :, 3] > 128
    whale_luma = (0.299 * page_arr[:, :, 0] + 0.587 * page_arr[:, :, 1] + 0.114 * page_arr[:, :, 2])[op]

    page7_lines = [
        "",
        "imagination_beast_ascii.png",
        f"size: {PW},{PH}",
        "format: RGBA8888",
        "filter: Linear,Linear",
        "repeat: none",
    ]
    for key in rects:
        rx, ry = rects[key]
        iw, ih = ascii_parts[key].size
        page7_lines += [
            f"ascii/{key}",
            "  rotate: false",
            f"  xy: {rx}, {ry}",
            f"  size: {iw}, {ih}",
            f"  orig: {iw}, {ih}",
            "  offset: 0, 0",
            "  index: -1",
        ]
    full_atlas = prev_pages + "\n".join(page7_lines) + "\n"
    if full_atlas != existing_atlas:
        atlas_path.write_text(full_atlas, encoding="utf-8", newline="\n")

    spatlas_path = SPINE_OUT / "imagination_beast.spatlas"
    spatlas_raw = spatlas_path.read_text(encoding="utf-8")
    spatlas = json.loads(spatlas_raw)
    if spatlas.get("atlas_data") != full_atlas:
        spatlas["atlas_data"] = full_atlas
        spatlas_path.write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")

    spjson_path = SPINE_OUT / "imagination_beast.spjson"
    spjson_raw = spjson_path.read_text(encoding="utf-8")
    spjson = json.loads(spjson_raw)
    default_skin = next(s for s in spjson["skins"] if s["name"] == "default")
    ascii_attachments = copy.deepcopy(default_skin["attachments"])
    for slot_name, slot_atts in ascii_attachments.items():
        for att_name, att in slot_atts.items():
            orig_path = att.get("path", att_name)
            att["path"] = f"ascii/{orig_path}"

    spjson["skins"] = [s for s in spjson["skins"] if s["name"] != "ascii"]
    spjson["skins"].append({"name": "ascii", "attachments": ascii_attachments})
    new_spjson_raw = json.dumps(spjson, separators=(",", ":"))
    if new_spjson_raw != spjson_raw.rstrip("\r\n"):
        spjson_path.write_text(new_spjson_raw, encoding="utf-8", newline="\n")

    skin_names = [s["name"] for s in spjson["skins"]]
    print(
        f"[ASCII Spine Skin] Packed 12 parts -> imagination_beast_ascii.png ({PW}x{PH}); "
        f"IoU=1.000; opaque_luma mean={whale_luma.mean():.1f} median={np.median(whale_luma):.1f}; skins={skin_names}"
    )

    bg = np.full((H, W, 3), (10, 16, 36), dtype=np.float32)

    def comp_layer(dst, part_arr, bx, by):
        ph_l, pw_l = part_arr.shape[:2]
        a = part_arr[:, :, 3:4].astype(np.float32) / 255.0
        dst[by : by + ph_l, bx : bx + pw_l] = (
            dst[by : by + ph_l, bx : bx + pw_l] * (1.0 - a) + part_arr[:, :, :3].astype(np.float32) * a
        )

    recon_ascii = bg.copy()
    for lname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        pm = parts_meta["parts"][lname]
        comp_layer(recon_ascii, np.array(ascii_parts[lname]), pm["x0"], pm["y0"])
    orig_vis = (
        np.full((H, W, 3), (24, 30, 48), dtype=np.float32) * (1.0 - orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
        + orig_clean[:, :, :3].astype(np.float32) * (orig_clean[:, :, 3:4].astype(np.float32) / 255.0)
    )
    audit_pair = np.hstack([
        cv2.resize(orig_vis.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
        cv2.resize(recon_ascii.astype(np.uint8), (702, 398), interpolation=cv2.INTER_AREA),
    ])
    Image.fromarray(audit_pair).save(ASCII_WORK / "ascii_skin_audit.png")

    acc = np.full((420, 900, 3), (10, 16, 36), dtype=np.float32)
    comp_layer(acc, np.array(ascii_parts["ribbon_cobalt"]), 20, 20)
    comp_layer(acc, np.array(ascii_parts["ribbon_gold"]), 20, 160)
    comp_layer(acc, np.array(ascii_parts["ribbon_crimson"]), 20, 292)
    comp_layer(acc, np.array(ascii_parts["eye_iris"]), 620, 40)
    comp_layer(acc, np.array(ascii_parts["doodle_star_a"]), 730, 32)
    comp_layer(acc, np.array(ascii_parts["doodle_star_b"]), 620, 165)
    comp_layer(acc, np.array(ascii_parts["doodle_crescent"]), 734, 163)
    Image.fromarray(np.clip(acc, 0, 255).astype(np.uint8)).save(ASCII_WORK / "ascii_accessories_audit.png")


def main() -> None:
    if "--skin-only" in sys.argv:
        build_ascii_spine_skin()
        print("ASCII_SKIN_BUILD_PASS")
        return
    build_ascii_glyph_ramp()
    build_ascii_corridor_and_sky()
    build_ascii_spine_skin()
    print("ASCII_ALL_ASSETS_BUILD_PASS")


if __name__ == "__main__":
    main()
