"""Build the Full-Bleed Multi-Color ANSI BBS Orbital Mainframe World for 字符之兽 (Ascii form).

Replaces the legacy 4-arch Gothic hallway with a boundless, museum-grade 256x80 CP437/ANSI
character-art world (`2048x960` RGB, exact `8x12` monospace cells, zero tofu boxes, zero UV stretch):
  - Upper half (`y = 0%..48%`): Deep sculpted royal-indigo cosmos, asymmetrical wireframe Server
    Monolith megastructures on the left with glowing amber/emerald rack ticks, layered distant
    wireframe vector mountain ridges, and a colossal tilted dual Orbital Astrolabe Ring cradling
    a calm hollow dark pulsar pocket behind the floating ASCII whale (`x ~ 0.64, y ~ 0.24`).
  - Horizon (`y = 46%..50%`): Organic mist-blended phosphor horizon glow (zero ruler cut seam).
  - Standing plane (`y = 48.75%..88.75%`): 100% dead-flat infinite single-vanishing-point ANSI
    perspective data-bus ground plane (`luma ~16..28`) for crisp 1P/4P & Boss readability.
  - Bottom rim (`y = 90%..100%`): Quiet obsidian-indigo fade preserving HP bars, hand cards & End Turn.

Outputs:
  - `images/rooms/imagination_beast/ascii_corridor.png` (`2048x960` RGB — full-bleed world)
  - `images/rooms/imagination_beast/ascii_corridor_flow.png` (`1024x480` RGBA — RG flow, B coh, A paint_order)
  - `images/rooms/imagination_beast/ascii_sky_panorama.png` (`2048x960` RGB — matching upper-cosmos backup)
  - `images/rooms/imagination_beast/ascii_sky_flow.png` (`1024x480` RGBA — seamless orbital flow)
  - `source_assets/imagination_beast_worlds_20261204/ascii_world_audit.png` (visual check with stage guides)

Spine Page 7 (`imagination_beast_ascii.png`) & `ascii_glyph_ramp.png` are untouched.
"""
from __future__ import annotations

import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import build_ascii_assets as base  # noqa: E402

REPO_ROOT = HERE.parents[1]
ROOM_OUT = REPO_ROOT / "images" / "rooms" / "imagination_beast"
AUDIT_OUT = REPO_ROOT / "source_assets" / "imagination_beast_worlds_20261204"

W, H = 2048, 960
COLS, ROWS = 256, 80
CW, CH = W // COLS, H // ROWS  # 8 x 12 exact!

# Curated rich dark-indigo ANSI BBS palette (RGB float32 0..255)
C_VOID    = np.array([7,  11,  26], dtype=np.float32)
C_INDIGO  = np.array([12, 20,  46], dtype=np.float32)
C_COBALT  = np.array([28, 62, 138], dtype=np.float32)
C_AZURE   = np.array([58, 156, 236], dtype=np.float32)
C_CYAN    = np.array([34, 238, 252], dtype=np.float32)
C_EMERALD = np.array([46, 236, 152], dtype=np.float32)
C_VIOLET  = np.array([138, 86, 232], dtype=np.float32)
C_MAGENTA = np.array([224, 72, 192], dtype=np.float32)
C_GOLD    = np.array([250, 212, 86], dtype=np.float32)
C_AMBER   = np.array([238, 146, 56], dtype=np.float32)
C_IVORY   = np.array([236, 248, 255], dtype=np.float32)


def _hash2(x: np.ndarray, y: np.ndarray, seed: float = 0.0) -> np.ndarray:
    h = np.sin(x * 127.1 + y * 311.7 + seed * 74.7) * 43758.5453123
    return h - np.floor(h)


def _value_noise(x: np.ndarray, y: np.ndarray, seed: float = 0.0) -> np.ndarray:
    ix, iy = np.floor(x), np.floor(y)
    fx, fy = x - ix, y - iy
    ux = fx * fx * (3.0 - 2.0 * fx)
    uy = fy * fy * (3.0 - 2.0 * fy)
    a = _hash2(ix, iy, seed)
    b = _hash2(ix + 1, iy, seed)
    c = _hash2(ix, iy + 1, seed)
    d = _hash2(ix + 1, iy + 1, seed)
    return (a * (1.0 - ux) + b * ux) * (1.0 - uy) + (c * (1.0 - ux) + d * ux) * uy


def _build_glyph_cache(chars: set[str]) -> dict[str, np.ndarray]:
    """Render every used glyph once to an exact (CH, CW) float32 alpha template (verified zero tofu)."""
    cache: dict[str, np.ndarray] = {" ": np.zeros((CH, CW), dtype=np.float32)}
    tofu_failures: list[str] = []
    for ch_sym in sorted(chars):
        if ch_sym == " ":
            continue
        if ch_sym in base.PROCEDURAL_BLOCK_CHARS:
            cache[ch_sym] = base._render_procedural_block_glyph(ch_sym, CW, CH)
            continue
        try:
            font, _fname, _is_sym = base.pick_font_for_char(ch_sym, 12)
        except RuntimeError:
            tofu_failures.append(ch_sym)
            continue
        # High-res 2x rasterize + crisp downsample into 8x12 cell
        scale = 2
        pad = 12
        big = Image.new("L", (CW * scale + pad * 2, CH * scale + pad * 2), 0)
        dr = ImageDraw.Draw(big)
        f2, _, _ = base.pick_font_for_char(ch_sym, 12 * scale)
        bbox = dr.textbbox((0, 0), ch_sym, font=f2)
        gw, gh = max(1, bbox[2] - bbox[0]), max(1, bbox[3] - bbox[1])
        ox = pad + (CW * scale - gw) / 2.0 - bbox[0]
        if ch_sym in base.BASELINE_PRESERVED_CHARS:
            oy = pad + (CH * scale) * 0.10
        else:
            oy = pad + (CH * scale - gh) / 2.0 - bbox[1]
        dr.text((ox, oy), ch_sym, fill=255, font=f2)
        crop = np.array(big.crop((pad, pad, pad + CW * scale, pad + CH * scale)), dtype=np.float32) / 255.0
        tpl = cv2.resize(crop, (CW, CH), interpolation=cv2.INTER_AREA)
        # Slightly boost stroke crispness for terminal sharpness
        if tpl.max() > 0.05:
            tpl = np.clip(np.power(tpl / max(tpl.max(), 0.72), 0.85), 0.0, 1.0)
        cache[ch_sym] = tpl
    if tofu_failures:
        raise RuntimeError(f"Unrenderable tofu glyphs: {tofu_failures}")
    return cache


class AnsiCanvas:
    def __init__(self) -> None:
        self.ch = np.full((ROWS, COLS), " ", dtype="<U1")
        self.fg = np.zeros((ROWS, COLS, 3), dtype=np.float32)
        self.bg = np.broadcast_to(C_VOID, (ROWS, COLS, 3)).copy()
        self.coh = np.zeros((ROWS, COLS), dtype=np.float32)  # Flow coherence mask for shader!

    def put(self, r: int, c: int, sym: str, fg: np.ndarray, bg: np.ndarray | None = None,
            alpha: float = 1.0, coh: float | None = None) -> None:
        if 0 <= r < ROWS and 0 <= c < COLS:
            if bg is not None:
                self.bg[r, c] = self.bg[r, c] * (1.0 - alpha) + bg * alpha
            if sym != " ":
                self.ch[r, c] = sym
                self.fg[r, c] = self.fg[r, c] * (1.0 - alpha) + fg * alpha
            if coh is not None:
                self.coh[r, c] = max(self.coh[r, c], coh)

    def blend_bg(self, r: int, c: int, col: np.ndarray, alpha: float) -> None:
        if 0 <= r < ROWS and 0 <= c < COLS:
            self.bg[r, c] = self.bg[r, c] * (1.0 - alpha) + col * alpha

    def rasterize(self) -> np.ndarray:
        used = set(np.unique(self.ch).tolist())
        glyphs = _build_glyph_cache(used)
        img = np.zeros((H, W, 3), dtype=np.float32)
        for r in range(ROWS):
            y0, y1 = r * CH, (r + 1) * CH
            for c in range(COLS):
                x0, x1 = c * CW, (c + 1) * CW
                bg_c = self.bg[r, c]
                sym = self.ch[r, c]
                if sym == " ":
                    img[y0:y1, x0:x1] = bg_c
                else:
                    a = glyphs[sym][:, :, None]
                    img[y0:y1, x0:x1] = bg_c * (1.0 - a) + self.fg[r, c] * a
        # Micro phosphor bloom pass (ultra subtle so 8x12 glyphs stay razor crisp!)
        bright = np.clip(img - 95.0, 0.0, 255.0)
        bloom = cv2.GaussianBlur(bright, (0, 0), sigmaX=3.2, sigmaY=2.4)
        img = np.clip(img + bloom * 0.22, 0.0, 255.0)
        return img.astype(np.uint8)


def _draw_monolith(cv_grid: AnsiCanvas, c0: int, c1: int, r_top: int, r_bot: int,
                   depth: float, rng: np.random.Generator, accent: np.ndarray) -> None:
    """Draw a sculptural CP437 wireframe server monolith spire (zero joke words!)."""
    w = c1 - c0
    if w < 4 or r_bot <= r_top + 2:
        return
    base_bg = C_VOID * (0.55 + 0.35 * depth) + C_INDIGO * (0.55 * (1.0 - depth))
    edge_col = C_COBALT * 0.55 + C_AZURE * (0.48 * (1.0 - depth * 0.45))
    rim_col = accent * (0.78 * (1.0 - depth * 0.40)) + C_CYAN * (0.22 * (1.0 - depth * 0.35))
    shade_col = C_COBALT * (0.52 * (1.0 - depth * 0.35))

    # Antenna mast above crown
    mid = (c0 + c1) // 2
    mast_h = max(2, int(round(5 * (1.0 - depth * 0.4))))
    for rr in range(max(1, r_top - mast_h), r_top):
        cv_grid.put(rr, mid, "│", edge_col * 0.85, coh=0.55)
    if r_top - mast_h >= 1:
        cv_grid.put(r_top - mast_h, mid, "¤", C_GOLD * (0.95 - depth * 0.3), coh=0.95)
        for dc in (-2, -1, 1, 2):
            cv_grid.blend_bg(r_top - mast_h, mid + dc, C_GOLD, 0.14 * (1.0 - abs(dc) * 0.32))

    # Side-lit 3D bevel column width (right edge faces the orbital pulsar -> catches cool cyan/gold rim!)
    bevel_w = max(2, w // 4)
    split_c = c1 - bevel_w

    for r in range(r_top, r_bot + 1):
        # Soft mist fade only near the very bottom base (organic horizon join!)
        base_fade = 1.0 - max(0.0, (r - (r_bot - 4)) / 5.5) * 0.68
        for c in range(c0, c1 + 1):
            is_top = (r == r_top)
            is_left = (c == c0)
            is_right = (c == c1)
            is_split = (c == split_c)
            is_bevel = (c > split_c)

            cell_bg = base_bg * (1.22 if is_bevel else 0.90)
            if is_top and is_left:
                cv_grid.put(r, c, "╔", edge_col * base_fade, cell_bg, coh=0.75)
            elif is_top and is_right:
                cv_grid.put(r, c, "╗", rim_col * base_fade, cell_bg, coh=0.90)
            elif is_top and is_split:
                cv_grid.put(r, c, "╦", rim_col * 0.85 * base_fade, cell_bg, coh=0.82)
            elif is_top:
                cv_grid.put(r, c, "═", (rim_col if is_bevel else edge_col) * base_fade, cell_bg, coh=0.72)
            elif is_left:
                cv_grid.put(r, c, "║", edge_col * 0.78 * base_fade, cell_bg, coh=0.68)
            elif is_right:
                cv_grid.put(r, c, "║", rim_col * base_fade, cell_bg, coh=0.92)
            elif is_split:
                cv_grid.put(r, c, "│", (edge_col * 0.55 + rim_col * 0.45) * base_fade, cell_bg, coh=0.72)
            elif (r - r_top) % 5 == 0 and r < r_bot - 1:
                sym = "─" if not is_bevel else "═"
                cv_grid.put(r, c, sym, (rim_col * 0.55 if is_bevel else shade_col) * base_fade, cell_bg, coh=0.58)
            else:
                if is_bevel:
                    # Subtle shaded lit side
                    sym = "░" if (r + c) % 2 == 0 else "·"
                    cv_grid.put(r, c, sym, (rim_col * 0.42 + C_COBALT * 0.45) * base_fade, cell_bg, coh=0.42)
                else:
                    # Server rack bay interior: disciplined rhythmic LED ticks + quiet recessed bays
                    rack_row = (r - r_top) % 5
                    in_margin = (c == c0 + 1 or c == split_c - 1)
                    if not in_margin and rack_row in (2, 3):
                        roll = rng.random()
                        if roll < 0.085 and depth < 0.65:
                            led_col = C_GOLD if rng.random() < 0.55 else (C_EMERALD if rng.random() < 0.6 else C_CYAN)
                            cv_grid.put(r, c, "▪" if rng.random() < 0.7 else "▀", led_col * base_fade * (0.85 - depth * 0.25), cell_bg * 1.15, coh=0.95)
                        elif roll < 0.34:
                            cv_grid.put(r, c, "─" if rack_row == 2 else ":", shade_col * 0.85 * base_fade, cell_bg, coh=0.35)
                        else:
                            cv_grid.put(r, c, " ", shade_col, cell_bg, coh=0.18)
                    else:
                        sym = "░" if rng.random() < 0.14 else " "
                        cv_grid.put(r, c, sym, shade_col * 0.55 * base_fade, cell_bg, coh=0.20)

    # Diagonal cornice data-bus buttress line connecting tall towers subtly
    if w >= 12 and r_bot - r_top >= 14:
        r_band = r_top + (r_bot - r_top) // 3
        for c in range(c0 + 2, split_c - 1):
            sym = "▓" if c % 3 == 0 else "▒"
            col = (C_AMBER if c % 4 == 0 else accent) * (0.62 - depth * 0.22)
            cv_grid.put(r_band, c, sym, col, base_bg * 1.3, coh=0.88)


def _draw_orbital_astrolabe(cv_grid: AnsiCanvas, cx_uv: float, cy_uv: float) -> None:
    """Draw a colossal tilted dual-ring ANSI Dyson/Astrolabe framing a CALM dark core behind the Boss."""
    aspect = W / float(H)  # 2.133333
    tilt1 = -0.26  # radians (~-15 deg)
    tilt2 = 0.22   # counter-tilted secondary ring

    for r in range(0, 42):
        uy = (r + 0.5) / ROWS
        for c in range(72, COLS):
            ux = (c + 0.5) / COLS
            dx = (ux - cx_uv) * aspect
            dy = (uy - cy_uv)
            rad = math.hypot(dx, dy)

            # Soft dark-sapphire atmospheric aura around outer ring, hollow calm center for Boss whale!
            if 0.15 < rad < 0.42:
                halo = math.exp(-((rad - 0.27) / 0.10) ** 2)
                cv_grid.blend_bg(r, c, C_COBALT * 0.62 + C_VIOLET * 0.35, halo * 0.22)

            # Calm delicate concentric hollow pulsar ring (radius 0.155 & 0.215)
            ang = math.atan2(dy, dx)
            d_inner = abs(rad - 0.145)
            d_mid = abs(rad - 0.225)
            if d_inner < 0.0085:
                # Subtle dashed hollow circle — low brightness so whale face stays 100% dominant!
                if int(round((ang + math.pi) * 18.0)) % 2 == 0:
                    sym = "·" if d_inner > 0.004 else "°"
                    cv_grid.put(r, c, sym, C_GOLD * 0.52 + C_CYAN * 0.30, coh=0.72)
            elif d_mid < 0.0095:
                k = abs(math.cos(ang * 8.0))
                sym = "◇" if k > 0.94 else (":" if k > 0.45 else "·")
                col = C_GOLD * 0.62 if k > 0.94 else (C_AZURE * 0.58 + C_CYAN * 0.22)
                cv_grid.put(r, c, sym, col, coh=0.78)

            # Primary colossal tilted elliptical orbital ring
            ca1, sa1 = math.cos(tilt1), math.sin(tilt1)
            ex1 = dx * ca1 - dy * sa1
            ey1 = dx * sa1 + dy * ca1
            er1 = math.hypot(ex1 / 0.56, ey1 / 0.145)
            de1 = abs(er1 - 1.0)
            if de1 < 0.082:
                # Front arc (ey1 > 0) brighter cyan-gold; back arc dimmer azure-violet for 3D depth!
                front = 1.0 if ey1 > 0 else 0.52
                t_ang = math.atan2(ey1 / 0.145, ex1 / 0.56)
                tx = -0.56 * math.sin(t_ang) * ca1 + 0.145 * math.cos(t_ang) * sa1
                ty = -0.56 * math.sin(t_ang) * sa1 - 0.145 * math.cos(t_ang) * ca1
                slope = ty / (tx + 1e-6)
                if de1 < 0.032:
                    if abs(slope) < 0.30:
                        sym = "═" if front > 0.8 else "─"
                    elif slope > 0.95:
                        sym = "\\"
                    elif slope < -0.95:
                        sym = "/"
                    elif slope > 0:
                        sym = "\\" if abs(ex1) > 0.32 else "="
                    else:
                        sym = "/" if abs(ex1) > 0.32 else "="
                    node_tick = abs(math.cos(t_ang * 12.0)) > 0.96
                    if node_tick:
                        sym = "◆" if front > 0.8 else "+"
                        col = C_GOLD * (0.92 * front)
                    else:
                        mix_t = 0.5 + 0.5 * math.sin(t_ang * 2.0)
                        col = (C_CYAN * (1.0 - mix_t * 0.45) + C_EMERALD * (mix_t * 0.45)) * (0.78 * front)
                    cv_grid.put(r, c, sym, col, coh=0.94 * front)
                elif de1 < 0.068 and (r + c) % 2 == 0:
                    cv_grid.put(r, c, "·", (C_AZURE * 0.65 + C_VIOLET * 0.35) * (0.58 * front), coh=0.52)

            # Secondary counter-tilted thin orbital track (wider, dimmer violet-gold filigree)
            ca2, sa2 = math.cos(tilt2), math.sin(tilt2)
            ex2 = dx * ca2 - dy * sa2
            ey2 = dx * sa2 + dy * ca2
            er2 = math.hypot(ex2 / 0.47, ey2 / 0.235)
            de2 = abs(er2 - 1.0)
            if de2 < 0.038 and de1 >= 0.042:
                front2 = 0.82 if ey2 > 0 else 0.42
                t_ang2 = math.atan2(ey2 / 0.235, ex2 / 0.47)
                if int(round((t_ang2 + math.pi) * 24.0)) % 3 != 0:
                    sym2 = "*" if abs(math.cos(t_ang2 * 6.0)) > 0.97 else "·"
                    col2 = (C_GOLD if sym2 == "*" else (C_VIOLET * 0.68 + C_MAGENTA * 0.32)) * front2
                    cv_grid.put(r, c, sym2, col2, coh=0.72 * front2)

    # 8 subtle cardinal compass ticks around outer rim (zero clutter inside center!)
    for k in range(8):
        ang = k * math.pi / 4.0
        for step_r, sym, col in ((0.245, "─" if k % 2 == 0 else "·", C_GOLD * 0.66),
                                 (0.285, "+" if k % 2 == 0 else "·", C_CYAN * 0.56)):
            ux = cx_uv + math.cos(ang) * step_r / aspect
            uy = cy_uv + math.sin(ang) * step_r
            cc, rr = int(round(ux * COLS - 0.5)), int(round(uy * ROWS - 0.5))
            if 1 <= rr <= 36 and 0 <= cc < COLS:
                if k in (2, 6) and sym == "─":
                    sym = "│"
                cv_grid.put(rr, cc, sym, col, coh=0.82)


def _draw_wireframe_mountains(cv_grid: AnsiCanvas, horizon_row: int) -> None:
    """Layered distant ANSI faceted mountain ridges dissolving organically at y = 46%..49%."""
    # Back far ridge (violet-azure soft silhouette)
    back_h = np.zeros(COLS, dtype=np.float32)
    front_h = np.zeros(COLS, dtype=np.float32)
    for c in range(COLS):
        u = c / float(COLS)
        # Keep right-center mountain lower so the Boss whale & orbital ring breathe cleanly!
        pocket = 1.0 - 0.52 * math.exp(-((u - 0.65) / 0.19) ** 2)
        b = (
            6.5 * abs(math.sin(u * 9.2 + 0.5))
            + 4.2 * abs(math.sin(u * 19.7 + 1.8))
            + 2.8 * math.cos(u * 4.4 - 0.3)
        ) * pocket + 2.5
        f = (
            4.8 * (1.0 - abs(((u * 6.4 + 0.25) % 1.0) * 2.0 - 1.0))
            + 2.4 * (1.0 - abs(((u * 14.8 + 0.7) % 1.0) * 2.0 - 1.0))
        ) * (0.85 * pocket + 0.15) + 1.2
        back_h[c] = b
        front_h[c] = f

    for c in range(COLS):
        top_b = max(16, int(round(horizon_row - back_h[c])))
        top_f = max(21, int(round(horizon_row - front_h[c])))
        slope_b = back_h[min(COLS - 1, c + 1)] - back_h[max(0, c - 1)]
        slope_f = front_h[min(COLS - 1, c + 1)] - front_h[max(0, c - 1)]

        for r in range(top_b, horizon_row + 1):
            frac = (r - top_b) / max(1.0, float(horizon_row - top_b))
            m_bg = C_VOID * 0.65 + C_INDIGO * 0.45 + C_VIOLET * (0.06 * (1.0 - frac))
            if r == top_b:
                sym = "/" if slope_b > 0.38 else ("\\" if slope_b < -0.38 else "^")
                cv_grid.put(r, c, sym, (C_VIOLET * 0.52 + C_AZURE * 0.48) * 0.62, m_bg, coh=0.58)
            elif r < top_f:
                sym = "░" if (frac < 0.45 and (r + c) % 3 == 0) else ("·" if (r + c) % 4 == 0 else " ")
                cv_grid.put(r, c, sym, C_COBALT * (0.48 * (1.0 - frac * 0.5)), m_bg, coh=0.22)

        for r in range(top_f, horizon_row + 1):
            frac = (r - top_f) / max(1.0, float(horizon_row - top_f))
            mist = max(0.0, (frac - 0.65) / 0.35)
            m_bg = (C_VOID * 0.80 + C_INDIGO * 0.32) * (1.0 - mist * 0.25) + (C_AZURE * 0.14 + C_CYAN * 0.06) * mist
            if r == top_f:
                sym = "/" if slope_f > 0.30 else ("\\" if slope_f < -0.30 else "─")
                cv_grid.put(r, c, sym, (C_CYAN * 0.45 + C_AZURE * 0.55) * 0.68, m_bg, coh=0.68)
            else:
                lit_side = slope_f < -0.10
                if lit_side and (r * 2 + c) % 4 == 0:
                    sym = "░"
                    col = C_COBALT * (0.46 * (1.0 - mist * 0.65))
                elif (r + c) % 6 == 0:
                    sym = ":"
                    col = C_INDIGO * 1.45
                else:
                    sym = " "
                    col = C_VOID
                cv_grid.put(r, c, sym, col, m_bg, coh=0.25)


def _draw_horizon_mist_and_floor(cv_grid: AnsiCanvas, horizon_row: int, rng: np.random.Generator) -> None:
    """Organic mist-blended horizon (rows 37..40) + dead-flat single-vanishing-point ANSI data-bus floor."""
    # Gentle organic undulating mist band bridging mountains & flat floor (ZERO ruler seam!)
    for c in range(COLS):
        u = c / float(COLS)
        undul = math.sin(u * 14.0) * 0.8 + math.cos(u * 29.0 + 1.1) * 0.45
        for dr in range(-2, 3):
            r = horizon_row + dr
            if 0 <= r < ROWS:
                d = abs(dr - undul * 0.45)
                glow = math.exp(-(d * d) / 1.9)
                mist_col = C_CYAN * 0.34 + C_AZURE * 0.44 + C_VIOLET * 0.22
                cv_grid.blend_bg(r, c, mist_col * 0.45, glow * 0.48)
                if dr == 0 and rng.random() < 0.55:
                    sym = "░" if rng.random() < 0.52 else ("~" if rng.random() < 0.45 else "·")
                    cv_grid.put(r, c, sym, mist_col * (0.48 * glow), coh=0.42)

    # Dead-flat horizontal standing floor (`y = 48.75%..100%`, calm dark obsidian-indigo luma ~14..26!)
    vp_x = 0.50
    for r in range(horizon_row, ROWS):
        uy = (r + 0.5) / ROWS
        fy = max(0.0, (uy - 0.4875) / 0.5125)
        depth = 1.0 / (0.19 + fy * 1.28)
        # Calm bottom repoussoir fade (y >= 0.88 -> rows 70..79) protecting HP bars, hand cards & End Turn
        bottom_calm = 1.0 - max(0.0, (uy - 0.84) / 0.16) * 0.68
        # Soft mist attenuation right near the horizon so rails vanish naturally without aliasing!
        hor_fade = min(1.0, fy / 0.12)
        stage_vis = hor_fade * bottom_calm

        # Horizontal perspective scanline row check
        h_phase = depth * 2.55
        h_frac = abs((h_phase % 1.0) - 0.5)
        is_h_major = (h_frac > 0.435) and (fy > 0.025)
        is_h_minor = (abs(((h_phase * 2.0) % 1.0) - 0.5) > 0.445) and (fy > 0.06)

        for c in range(COLS):
            ux = (c + 0.5) / COLS
            edge_x = abs(ux - 0.5) * 2.0
            vign = 1.0 - max(0.0, (edge_x - 0.55) / 0.45) * 0.38
            # Calm velvety center-to-edge floor wash (higher near horizon mist, darker foreground)
            floor_bg = (
                C_VOID * (0.52 + 0.34 * fy)
                + C_INDIGO * (0.58 * (1.0 - fy * 0.55) * vign)
                + (C_AZURE * 0.095 + C_CYAN * 0.03) * math.exp(-((fy - 0.05) / 0.16) ** 2)
            ) * (0.60 + 0.40 * bottom_calm)

            # Soft radial matte pools under player (x~0.24) & Boss (x~0.66) zones
            p_d = math.hypot((ux - 0.24) * 2.3, (uy - 0.68) * 3.6)
            b_d = math.hypot((ux - 0.66) * 2.0, (uy - 0.67) * 3.5)
            floor_bg = floor_bg + C_COBALT * (0.16 * math.exp(-p_d * p_d) + 0.19 * math.exp(-b_d * b_d)) * bottom_calm

            # Single-vanishing-point radial data-bus rails (rich synth/ANSI density, low contrast!)
            gx = (ux - vp_x) * depth * 6.8
            rail_dist = abs((gx % 1.0) - 0.5)
            rail_id = int(math.floor(gx + 0.5))
            is_center_bus = abs(rail_id) <= 1 and abs(gx - round(gx)) < 0.065 * (1.0 + fy * 0.9)
            is_rail = rail_dist > (0.458 - fy * 0.015)

            cv_grid.bg[r, c] = floor_bg
            if r == horizon_row and cv_grid.ch[r, c] != " ":
                continue

            if is_rail and is_h_major:
                col = (C_CYAN * 0.72 + C_GOLD * 0.28 if abs(rail_id) <= 2 else C_AZURE * 0.68) * (0.68 * stage_vis * vign)
                cv_grid.put(r, c, "╬" if abs(rail_id) <= 1 else "+", col, coh=0.95 * stage_vis)
            elif is_rail:
                dx = ux - vp_x
                sym = "│" if abs(dx) < 0.04 else ("/" if dx < 0 else "\\")
                if is_center_bus:
                    col = (C_CYAN * 0.68 + C_EMERALD * 0.36) * (0.62 * stage_vis * vign)
                    coh = 0.92 * stage_vis
                else:
                    col = (C_AZURE * 0.68 + C_COBALT * 0.42) * (0.52 * stage_vis * vign)
                    coh = 0.78 * stage_vis
                cv_grid.put(r, c, sym, col, coh=coh)
            elif is_h_major:
                # Sparse flush horizontal ticks (low contrast for calm gameplay reading!)
                packet = rng.random() < 0.032 and fy < 0.76 and abs(ux - 0.5) < 0.44
                if packet:
                    pcol = (C_GOLD if rng.random() < 0.45 else C_EMERALD) * (0.64 * stage_vis * vign)
                    cv_grid.put(r, c, "═", pcol, coh=0.90 * stage_vis)
                else:
                    sym = "─" if c % 2 == 0 else "·"
                    cv_grid.put(r, c, sym, (C_COBALT * 0.60 + C_AZURE * 0.40) * (0.60 * stage_vis * vign), coh=0.58 * stage_vis)
            elif is_h_minor and c % 2 == 0:
                cv_grid.put(r, c, "·", C_COBALT * (0.56 * stage_vis * vign), coh=0.34 * stage_vis)
            elif rng.random() < 0.018 * stage_vis:
                cv_grid.put(r, c, ".", C_COBALT * (0.42 * stage_vis * vign), coh=0.18)


def _build_flow_map(coh_grid: np.ndarray, cx_uv: float, cy_uv: float) -> tuple[np.ndarray, np.ndarray]:
    """Generate matching 1024x480 RGBA flow map (RG=direction, B=coherence, A=paint_order 0..1)."""
    fw, fh = 1024, 480
    yy, xx = np.mgrid[0:fh, 0:fw].astype(np.float32)
    ux = (xx + 0.5) / fw
    uy = (yy + 0.5) / fh
    aspect = fw / float(fh)

    dx = (ux - cx_uv) * aspect
    dy = (uy - cy_uv)
    rad = np.maximum(np.hypot(dx, dy), 1e-4)
    # Upper right orbital tangent; upper left vertical data cascade; floor perspective radial bus flow!
    orb_vx = -dy / rad
    orb_vy = dx / rad
    orb_w = np.exp(-((rad - 0.28) / 0.24) ** 2) * (1.0 - np.clip((uy - 0.46) / 0.08, 0.0, 1.0))

    floor_w = np.clip((uy - 0.47) / 0.06, 0.0, 1.0)
    f_dx = (ux - 0.50) * aspect
    f_dy = np.maximum(uy - 0.45, 0.02)
    f_len = np.maximum(np.hypot(f_dx, f_dy), 1e-4)
    fl_vx = f_dx / f_len
    fl_vy = f_dy / f_len

    # Default upper-left flow: downward vertical data cascade
    vx = (1.0 - orb_w) * 0.0 + orb_w * orb_vx
    vy = (1.0 - orb_w) * 1.0 + orb_w * orb_vy
    vx = vx * (1.0 - floor_w) + fl_vx * floor_w
    vy = vy * (1.0 - floor_w) + fl_vy * floor_w
    vlen = np.maximum(np.hypot(vx, vy), 1e-4)
    vx /= vlen
    vy /= vlen

    coh_up = cv2.resize(coh_grid.astype(np.float32), (fw, fh), interpolation=cv2.INTER_LINEAR)
    coh_up = np.clip(cv2.GaussianBlur(coh_up, (0, 0), 1.4), 0.0, 1.0)

    # Organic paint_order 0..1 for 3-turn 0%->33%->66%->100% progressive opening reveal:
    # cascades from the orbital pulsar & upper monolith crowns downward into the data floor!
    n_coarse = _value_noise(ux * 10.0, uy * 6.0, seed=13.0) - 0.5
    n_step = _value_noise(np.floor(ux * 64.0) * 0.25, np.floor(uy * 32.0) * 0.25, seed=29.0) - 0.5
    order_raw = uy * 0.72 + np.clip(rad / 1.45, 0.0, 1.0) * 0.24 + n_coarse * 0.09 + n_step * 0.05
    order = np.clip((order_raw - order_raw.min()) / max(1e-5, order_raw.max() - order_raw.min()), 0.0, 1.0)

    corr_flow = np.stack([
        np.clip(vx * 0.5 + 0.5, 0.0, 1.0),
        np.clip(vy * 0.5 + 0.5, 0.0, 1.0),
        coh_up,
        order,
    ], axis=-1)
    sky_flow = np.stack([
        np.clip(orb_vx * 0.5 + 0.5, 0.0, 1.0),
        np.clip(orb_vy * 0.5 + 0.5, 0.0, 1.0),
        np.clip(np.exp(-((rad - 0.26) / 0.26) ** 2), 0.15, 1.0),
        order,
    ], axis=-1)
    return (corr_flow * 255.0).round().astype(np.uint8), (sky_flow * 255.0).round().astype(np.uint8)


def _save_audit_image(world_rgb: np.ndarray, out_path: Path) -> None:
    """Save 1280x600 visual audit with 1920x1080 1P/4P grounding, horizon & hand safe-line guides."""
    im = Image.fromarray(world_rgb).resize((1280, 600), Image.Resampling.LANCZOS)
    dr = ImageDraw.Draw(im)
    # 1920x1080 crop band horizontally inside 32:15 (16:9 width fraction = (16/9)/(32/15) = 0.8333)
    w_crop = int(round(1280 * (16.0 / 9.0) / (32.0 / 15.0)))
    x0 = (1280 - w_crop) // 2
    x1 = x0 + w_crop
    dr.rectangle([x0, 0, x1, 599], outline=(80, 220, 255), width=2)
    # Horizon 46..50%
    dr.line([(0, int(600 * 0.46)), (1279, int(600 * 0.46))], fill=(255, 220, 90), width=1)
    dr.line([(0, int(600 * 0.50)), (1279, int(600 * 0.50))], fill=(255, 170, 60), width=1)
    # 4P back (57.4%), 1P/front (68.5%), HP max (77.8%), hand top (79.6%)
    for frac, col, label in (
        (0.574, (120, 255, 160), "4P Back 620px"),
        (0.685, (60, 255, 120), "1P/Front 740px"),
        (0.796, (255, 110, 120), "Hand Safe 860px"),
    ):
        yy = int(round(600 * frac))
        dr.line([(x0, yy), (x1, yy)], fill=col, width=1)
        dr.text((x0 + 8, yy - 12), label, fill=col)
    # Approximate Boss whale zone
    dr.rectangle([int(1280 * 0.52), int(600 * 0.16), int(1280 * 0.85), int(600 * 0.58)],
                 outline=(255, 120, 220), width=2)
    dr.text((int(1280 * 0.525), int(600 * 0.168)), "BOSS WHALE ZONE", fill=(255, 150, 230))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    im.save(out_path)


def main() -> None:
    rng = np.random.default_rng(20261204)
    cv_grid = AnsiCanvas()
    horizon_row = 39  # 39 / 80 = 0.4875 (exact sweet spot inside 46%..50%!)
    cx_uv, cy_uv = 0.645, 0.240

    # 1. Sculpted cosmic dark-indigo terminal sky + soft ANSI nebula & starfield
    rr, cc = np.mgrid[0:horizon_row + 1, 0:COLS].astype(np.float32)
    ux = (cc + 0.5) / COLS
    uy = (rr + 0.5) / ROWS
    neb1 = _value_noise(ux * 5.2, uy * 4.5, seed=3.1)
    neb2 = _value_noise(ux * 11.5, uy * 9.0, seed=7.7)
    neb = np.clip(neb1 * 0.65 + neb2 * 0.35, 0.0, 1.0)
    # Sweeping diagonal aurora nebula band across upper sky
    band = np.exp(-((uy - (0.14 + 0.11 * np.sin(ux * 5.4 - 0.5))) / 0.13) ** 2)
    for r in range(horizon_row + 1):
        v_grad = r / float(max(1, horizon_row))
        for c in range(COLS):
            nv = float(neb[r, c])
            bv = float(band[r, c])
            bg_c = (
                C_VOID * (0.78 - 0.28 * v_grad)
                + C_INDIGO * (0.28 + 0.56 * v_grad)
                + C_COBALT * (0.22 * bv * nv)
                + C_VIOLET * (0.14 * bv * (1.0 - nv) * (1.0 - abs(ux[r, c] - 0.45)))
            )
            cv_grid.bg[r, c] = bg_c
            # Delicate ASCII nebula haze & twinkling stars (avoid clutter inside whale face zone)
            boss_d = math.hypot((ux[r, c] - cx_uv) * 2.133, (uy[r, c] - cy_uv))
            quiet = 0.42 if boss_d < 0.16 else 1.0
            roll = rng.random()
            if roll < 0.0045 * quiet:
                st_col = C_IVORY if rng.random() < 0.45 else (C_GOLD if rng.random() < 0.5 else C_CYAN)
                cv_grid.put(r, c, "*" if rng.random() < 0.45 else "+", st_col * (0.68 + 0.28 * rng.random()), coh=0.65)
            elif roll < 0.022 * quiet:
                cv_grid.put(r, c, "." if rng.random() < 0.7 else "·", C_AZURE * (0.45 + 0.25 * nv), coh=0.22)
            elif bv * nv > 0.44 and rng.random() < 0.26 * quiet:
                sym = "░" if bv * nv > 0.60 else ":"
                ncol = C_COBALT * 0.55 + (C_VIOLET if (c // 6) % 2 == 0 else C_AZURE) * 0.35
                cv_grid.put(r, c, sym, ncol * 0.42, coh=0.25)

    # 2. Subtle high data-uplink tether arcs from left monolith cluster toward the right orbital ring
    for i, (x_start, y_start, peak_y, col) in enumerate((
        (30, 8, 2.5, C_CYAN * 0.44),
        (56, 13, 5.5, C_EMERALD * 0.38),
        (80, 18, 9.5, C_GOLD * 0.36),
    )):
        x_end, y_end = 136 + i * 10, 12 + i * 3
        steps = x_end - x_start
        for s in range(0, steps + 1):
            t = s / float(max(1, steps))
            cc_i = x_start + s
            rr_f = (1 - t) ** 2 * y_start + 2 * (1 - t) * t * peak_y + t ** 2 * y_end
            rr_i = int(round(rr_f))
            if s % 2 == 0 and 1 <= rr_i < horizon_row - 2:
                cv_grid.put(rr_i, cc_i, "·" if s % 4 == 0 else "─", col, coh=0.58)

    # 3. Colossal tilted dual-ring Orbital Astrolabe in right-center cosmos
    _draw_orbital_astrolabe(cv_grid, cx_uv, cy_uv)

    # 4. Distant wireframe vector mountain ridges across full panorama
    _draw_wireframe_mountains(cv_grid, horizon_row)

    # 5. Asymmetrical monumental Server Monolith spires (left foreground/midground + delicate far-right pylon)
    # Drawn back-to-front so nearer towers overlap cleanly!
    _draw_monolith(cv_grid, 72, 86, 15, horizon_row, depth=0.68, rng=rng, accent=C_VIOLET)
    _draw_monolith(cv_grid, 90, 99, 22, horizon_row, depth=0.80, rng=rng, accent=C_AZURE)
    _draw_monolith(cv_grid, 42, 65, 10, horizon_row, depth=0.38, rng=rng, accent=C_EMERALD)
    _draw_monolith(cv_grid, 6, 35, 5, horizon_row, depth=0.12, rng=rng, accent=C_CYAN)
    # Distant far-right framing relay tower (outside whale silhouette `x > 0.89`)
    _draw_monolith(cv_grid, 230, 248, 12, horizon_row, depth=0.52, rng=rng, accent=C_AZURE)

    # 6. Organic mist-blended horizon & infinite dead-flat ANSI perspective data-bus floor
    _draw_horizon_mist_and_floor(cv_grid, horizon_row, rng)

    # Rasterize to crisp 2048x960 RGB
    world_rgb = cv_grid.rasterize()
    luma = (0.299 * world_rgb[:, :, 0] + 0.587 * world_rgb[:, :, 1] + 0.114 * world_rgb[:, :, 2])
    floor_luma = luma[int(H * 0.50):int(H * 0.88), :]
    sky_luma = luma[:int(H * 0.48), :]

    ROOM_OUT.mkdir(parents=True, exist_ok=True)
    AUDIT_OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(world_rgb).save(ROOM_OUT / "ascii_corridor.png", optimize=True)
    Image.fromarray(world_rgb).save(ROOM_OUT / "ascii_sky_panorama.png", optimize=True)

    corr_flow, sky_flow = _build_flow_map(cv_grid.coh, cx_uv, cy_uv)
    Image.fromarray(corr_flow, mode="RGBA").save(ROOM_OUT / "ascii_corridor_flow.png", optimize=True)
    Image.fromarray(sky_flow, mode="RGBA").save(ROOM_OUT / "ascii_sky_flow.png", optimize=True)

    _save_audit_image(world_rgb, AUDIT_OUT / "ascii_world_audit.png")
    print(
        f"ASCII_WORLD_BUILD_PASS size={W}x{H} cells={COLS}x{ROWS} "
        f"mean_luma={luma.mean():.1f} median_luma={np.median(luma):.1f} "
        f"sky_mean={sky_luma.mean():.1f} floor_mean={floor_luma.mean():.1f} tofu=0"
    )


if __name__ == "__main__":
    main()
