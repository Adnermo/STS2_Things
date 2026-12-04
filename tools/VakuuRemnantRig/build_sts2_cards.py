"""Paint 100% original, hand-painted matte-gouache Slay the Spire 2 style card faces
for ThingsVakuuRemnant (3 held cards + deck stack cards) and build a preview comparison sheet.

Zero vanilla game textures are copied; all card frames, banners, type plaques, energy gems,
and brushwork are procedurally rendered in clean-room high resolution using our mod's own
bespoke STS2 card portraits (images/packed/card_portraits/token/things_vakuu_*.png).
"""
from __future__ import annotations

import math
from pathlib import Path
import numpy as np
import cv2
from PIL import Image, ImageDraw, ImageFilter

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PORTRAITS = ROOT / 'images' / 'packed' / 'card_portraits' / 'token'
OUT_CARDS = HERE / 'sts2_cards'
OUT_CARDS.mkdir(parents=True, exist_ok=True)

# Deterministic painterly grain generator
_RNG = np.random.default_rng(20261127)


def _rounded_rect_mask(w: int, h: int, x0: int, y0: int, x1: int, y1: int, r: int) -> np.ndarray:
    m = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(m)
    d.rounded_rectangle([x0, y0, x1, y1], radius=r, fill=255)
    return np.asarray(m, dtype=np.uint8)


def _make_portrait_window_mask(w: int, h: int, card_type: str,
                               px0: int, py0: int, px1: int, py1: int) -> np.ndarray:
    """Authentic STS2 portrait cutout silhouettes:
    - attack: V-tapered shallow shield bottom
    - skill : straight flat horizontal bottom
    - power : smooth curved U-arch bottom
    """
    m = np.zeros((h, w), dtype=np.uint8)
    cx = (px0 + px1) // 2
    if card_type == 'attack':
        # Straight sides down to y_shoulder, then V-taper to narrow flat center notch
        y_shoulder = py1 - int((py1 - py0) * 0.16)
        notch_w = int((px1 - px0) * 0.14)
        pts = np.array([
            [px0, py0],
            [px1, py0],
            [px1, y_shoulder],
            [cx + notch_w, py1],
            [cx - notch_w, py1],
            [px0, y_shoulder],
        ], np.int32)
        cv2.fillPoly(m, [pts], 255)
    elif card_type == 'power':
        # Straight upper half, smooth elliptical U-arch bottom
        arch_h = int((py1 - py0) * 0.44)
        y_mid = py1 - arch_h
        cv2.rectangle(m, (px0, py0), (px1, y_mid + 2), 255, -1)
        cv2.ellipse(m, (cx, y_mid), ((px1 - px0) // 2, arch_h), 0, 0, 180, 255, -1)
    else:
        # skill / colorless: crisp rectangular window
        cv2.rectangle(m, (px0, py0), (px1, py1), 255, -1)
    return m


def _paint_gouache_grain(h: int, w: int, seed_offset: int = 0) -> np.ndarray:
    """Subtle directional dry-brush gouache grain in [-1, 1]."""
    rng = np.random.default_rng(7700 + seed_offset)
    n1 = rng.normal(0.0, 1.0, (h // 4 + 2, w // 4 + 2)).astype(np.float32)
    n1 = cv2.resize(n1, (w, h), interpolation=cv2.INTER_CUBIC)
    # Slight diagonal brush streak
    k = np.zeros((9, 9), np.float32)
    for i in range(9):
        k[i, i] = 1.0 / 9.0
    n1 = cv2.filter2D(n1, -1, k)
    n2 = rng.normal(0.0, 1.0, (h // 2 + 1, w // 2 + 1)).astype(np.float32)
    n2 = cv2.resize(n2, (w, h), interpolation=cv2.INTER_LINEAR)
    return np.clip(n1 * 0.72 + n2 * 0.28, -2.0, 2.0)


def _draw_curved_banner(canvas: np.ndarray, cx: int, y_top: int, half_w: int, bh: int,
                        col_main: tuple[int, int, int], col_hi: tuple[int, int, int],
                        col_sh: tuple[int, int, int], ink: tuple[int, int, int]) -> None:
    """Draw authentic STS2 arched ribbon title banner with curled tails on both sides."""
    h, w = canvas.shape[:2]
    layer = np.zeros((h, w, 4), dtype=np.uint8)

    # 1. Curled ribbon tails behind left & right ends
    tail_h = int(bh * 0.85)
    for side in (-1, 1):
        ex = cx + side * half_w
        tail_pts = np.array([
            [ex - side * int(half_w * 0.14), y_top + int(bh * 0.36)],
            [ex + side * int(half_w * 0.08), y_top + int(bh * 0.44)],
            [ex + side * int(half_w * 0.16), y_top + int(bh * 0.96)],
            [ex + side * int(half_w * 0.02), y_top + int(bh * 0.84)],
            [ex - side * int(half_w * 0.12), y_top + int(bh * 0.98)],
            [ex - side * int(half_w * 0.16), y_top + int(bh * 0.56)],
        ], np.int32)
        cv2.fillPoly(layer, [tail_pts], (*col_sh, 255))
        cv2.polylines(layer, [tail_pts], True, (*ink, 255), 5, cv2.LINE_AA)

    # 2. Main gently arched ribbon body
    xs = np.linspace(-1.0, 1.0, 41)
    arch = 1.0 - xs * xs  # 0 at ends, 1 at center
    arch_drop = int(bh * 0.34)
    top_pts = []
    bot_pts = []
    for u, a in zip(xs, arch):
        px = int(round(cx + u * half_w))
        py_t = int(round(y_top + (1.0 - a) * arch_drop))
        py_b = int(round(py_t + bh * (0.78 + 0.12 * a)))
        top_pts.append([px, py_t])
        bot_pts.append([px, py_b])
    ribbon_pts = np.array(top_pts + bot_pts[::-1], np.int32)

    # Drop shadow behind ribbon
    sh_pts = ribbon_pts.copy()
    sh_pts[:, 1] += 8
    sh_layer = np.zeros((h, w, 4), dtype=np.uint8)
    cv2.fillPoly(sh_layer, [sh_pts], (18, 12, 20, 130))
    sh_layer = cv2.GaussianBlur(sh_layer, (11, 11), 3.0)
    _alpha_blend_into(canvas, sh_layer)

    # Base ribbon fill
    cv2.fillPoly(layer, [ribbon_pts], (*col_main, 255))

    # Top highlight bevel strip along upper curve
    hi_pts = []
    for u, a in zip(xs, arch):
        px = int(round(cx + u * (half_w - 6)))
        py_t = int(round(y_top + 4 + (1.0 - a) * arch_drop))
        hi_pts.append([px, py_t])
    for u, a in zip(xs[::-1], arch[::-1]):
        px = int(round(cx + u * (half_w - 6)))
        py_t = int(round(y_top + 4 + (1.0 - a) * arch_drop + bh * 0.22))
        hi_pts.append([px, py_t])
    cv2.fillPoly(layer, [np.array(hi_pts, np.int32)], (*col_hi, 175))

    # End-fold shadow wedges near left & right creases
    for side in (-1, 1):
        u0, u1 = (0.76, 1.0) if side > 0 else (-1.0, -0.76)
        fold_t, fold_b = [], []
        for u in np.linspace(u0, u1, 9):
            a = 1.0 - u * u
            px = int(round(cx + u * half_w))
            py_t = int(round(y_top + (1.0 - a) * arch_drop))
            py_b = int(round(py_t + bh * (0.78 + 0.12 * a)))
            fold_t.append([px, py_t])
            fold_b.append([px, py_b])
        cv2.fillPoly(layer, [np.array(fold_t + fold_b[::-1], np.int32)], (*col_sh, 175))

    # Stylized hand-painted title bar inside banner (textless, crisp warm cream)
    bar_pts = []
    bar_w = int(half_w * 0.56)
    for u in np.linspace(-1.0, 1.0, 21):
        uu = u * 0.56
        a = 1.0 - uu * uu
        px = int(round(cx + u * bar_w))
        py = int(round(y_top + (1.0 - a) * arch_drop + bh * 0.44))
        bar_pts.append([px, py])
    cv2.polylines(layer, [np.array(bar_pts, np.int32)], False, (52, 42, 38, 220), 17, cv2.LINE_AA)
    cv2.polylines(layer, [np.array(bar_pts, np.int32)], False, (236, 224, 196, 235), 9, cv2.LINE_AA)

    # Crisp hand-painted dark contour
    cv2.polylines(layer, [ribbon_pts], True, (*ink, 255), 5, cv2.LINE_AA)
    _alpha_blend_into(canvas, layer)


def _draw_energy_gem(canvas: np.ndarray, cx: int, cy: int, radius: int, style: str,
                     ink: tuple[int, int, int]) -> None:
    """Draw authentic Slay the Spire 2 class energy gems at top-left of each card:
    - ironclad   : faceted crimson-red octagon with fiery orange swirl
    - defect     : faceted cobalt-blue octagon with bright cyan swirl
    - necrobinder: faceted amethyst-magenta hexagon with orchid swirl
    - silent     : faceted emerald-green pentagon with jade swirl
    - regent     : 8-point starburst amber-orange gem with golden swirl
    - colorless  : circular slate-silver orb with pale mist swirl
    """
    h, w = canvas.shape[:2]
    layer = np.zeros((h, w, 4), dtype=np.uint8)

    palettes = {
        'ironclad':    ((186, 46, 36), (232, 92, 54), (126, 26, 24), (242, 148, 36), (255, 210, 96)),
        'defect':      ((48, 108, 174), (88, 158, 224), (30, 68, 122), (112, 198, 246), (186, 232, 255)),
        'necrobinder': ((154, 54, 118), (206, 98, 166), (98, 30, 76), (238, 142, 206), (252, 204, 236)),
        'silent':      ((38, 142, 86), (76, 192, 124), (22, 92, 54), (92, 216, 128), (176, 244, 184)),
        'regent':      ((208, 86, 24), (244, 134, 48), (144, 52, 14), (252, 196, 54), (255, 236, 148)),
        'colorless':   ((110, 112, 118), (156, 160, 168), (70, 72, 80), (196, 200, 208), (234, 236, 240)),
    }
    c_mid, c_hi, c_sh, c_core, c_core_hi = palettes[style]

    def poly_ring(n: int, rad: float, angle_off: float, squash_y: float = 1.0):
        pts = []
        for i in range(n):
            ang = angle_off + 2.0 * math.pi * i / n
            pts.append([int(round(cx + math.cos(ang) * rad)),
                        int(round(cy + math.sin(ang) * rad * squash_y))])
        return np.array(pts, np.int32)

    if style == 'regent':
        # 8-point starburst outer + octagon inner
        star = []
        for i in range(16):
            ang = -math.pi / 2 + math.pi * i / 8.0
            r = radius * (1.10 if i % 2 == 0 else 0.78)
            star.append([int(round(cx + math.cos(ang) * r)), int(round(cy + math.sin(ang) * r))])
        outer = np.array(star, np.int32)
        inner = poly_ring(8, radius * 0.68, math.pi / 8.0)
    elif style == 'necrobinder':
        outer = poly_ring(6, radius * 1.02, 0.0, 0.94)
        inner = poly_ring(6, radius * 0.68, 0.0, 0.94)
    elif style == 'silent':
        outer = poly_ring(5, radius * 1.04, -math.pi / 2.0)
        inner = poly_ring(5, radius * 0.68, -math.pi / 2.0)
    elif style == 'colorless':
        outer = poly_ring(24, radius * 0.96, 0.0)
        inner = poly_ring(24, radius * 0.68, 0.0)
    else:
        # ironclad / defect: iconic 8-sided chamfered octagon
        outer = poly_ring(8, radius * 1.02, math.pi / 8.0)
        inner = poly_ring(8, radius * 0.68, math.pi / 8.0)

    # Drop shadow
    sh = np.zeros((h, w, 4), dtype=np.uint8)
    sh_pts = outer.copy()
    sh_pts[:, 0] += 4
    sh_pts[:, 1] += 7
    cv2.fillPoly(sh, [sh_pts], (14, 10, 18, 165))
    sh = cv2.GaussianBlur(sh, (11, 11), 3.2)
    _alpha_blend_into(canvas, sh)

    # Outer gem body & faceted rim
    cv2.fillPoly(layer, [outer], (*c_mid, 255))
    if style != 'colorless':
        # Facet bevel highlights (top-right lit, bottom-left shadowed)
        n_v = len(outer)
        for i in range(n_v):
            j = (i + 1) % n_v
            ii = (i * len(inner)) // n_v
            jj = (j * len(inner)) // n_v
            quad = np.array([outer[i], outer[j], inner[jj], inner[ii]], np.int32)
            mid_v = (outer[i].astype(float) + outer[j].astype(float)) * 0.5 - np.array([cx, cy])
            dot = mid_v[0] * 0.45 - mid_v[1] * 0.85
            fc = c_hi if dot > 6 else (c_sh if dot < -6 else c_mid)
            cv2.fillPoly(layer, [quad], (*fc, 255))
            cv2.line(layer, tuple(outer[i]), tuple(inner[ii]), (*c_sh, 190), 2, cv2.LINE_AA)

    # Swirling luminous core
    cv2.fillPoly(layer, [inner], (*c_core, 255))
    cv2.circle(layer, (cx, cy), int(radius * 0.48), (*c_core_hi, 235), -1, cv2.LINE_AA)
    # 3 stylized swirl crescents inside core (iconic STS2 energy swirl)
    for k in range(3):
        a0 = k * 120 + 18
        cv2.ellipse(layer, (cx, cy), (int(radius * 0.50), int(radius * 0.50)),
                    0, a0, a0 + 62, (*c_mid, 175), max(3, radius // 9), cv2.LINE_AA)

    # Crisp dark outline
    cv2.polylines(layer, [outer], True, (*ink, 255), 5, cv2.LINE_AA)
    cv2.polylines(layer, [inner], True, (*c_sh, 180), 2, cv2.LINE_AA)

    _alpha_blend_into(canvas, layer)


def _alpha_blend_into(dst: np.ndarray, src: np.ndarray) -> None:
    """Alpha-composite RGBA uint8 src over RGBA uint8 dst in-place."""
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (src[..., :3].astype(np.float32) * sa +
               dst[..., :3].astype(np.float32) * da * (1.0 - sa)) / np.maximum(out_a, 1e-6)
    dst[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    dst[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)


def render_sts2_card(
    card_type: str,
    frame_style: str,
    rarity: str,
    portrait_path: Path,
    seed: int = 0,
    canvas_w: int = 440,
    canvas_h: int = 600,
) -> np.ndarray:
    """Render a complete, authentic Slay the Spire 2 card face on a padded RGBA canvas.

    Canvas includes clean margin around the card for the overhanging curved banner tails
    and overhanging top-left class energy gem (matching NCard.tscn!).
    Card outer rect sits inside [pad_x .. canvas_w - pad_x, pad_y .. canvas_h - pad_y].
    """
    # Render at 2x for ultra-crisp edges, then downsample cleanly
    S = 2
    W, H = canvas_w * S, canvas_h * S
    card_w, card_h = 340 * S, 476 * S  # exact STS2 0.714 card aspect ratio!
    cx, cy = W // 2, H // 2 + 12 * S
    x0, y0 = cx - card_w // 2, cy - card_h // 2
    x1, y1 = x0 + card_w, y0 + card_h

    ink = (36, 28, 36)  # unified with vakuu_remnant_clean.png dark plum-charcoal ink!

    frame_palettes = {
        # (frame_base, frame_hi, frame_shadow, inner_box_dark)
        'ironclad':    ((142, 46, 48), (178, 70, 68), (92, 28, 34), (58, 46, 48)),
        'defect':      ((56, 98, 134), (86, 136, 174), (36, 62, 92), (50, 50, 58)),
        'necrobinder': ((110, 62, 114), (146, 92, 150), (70, 38, 78), (54, 46, 58)),
        'silent':      ((54, 110, 78), (82, 146, 108), (34, 72, 52), (50, 54, 52)),
        'regent':      ((164, 108, 42), (206, 146, 68), (112, 70, 26), (58, 50, 44)),
        'colorless':   ((94, 96, 104), (132, 136, 146), (62, 64, 72), (52, 48, 54)),
    }
    rarity_palettes = {
        # (metal_main, metal_hi, metal_sh)
        'common':   ((142, 138, 136), (186, 182, 178), (88, 84, 86)),
        'uncommon': ((86, 152, 170), (136, 198, 212), (50, 98, 116)),
        'rare':     ((198, 156, 70), (236, 200, 112), (132, 96, 36)),
    }

    f_base, f_hi, f_sh, box_col = frame_palettes[frame_style]
    r_main, r_hi, r_sh = rarity_palettes[rarity]

    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    grain = _paint_gouache_grain(H, W, seed)

    # ------------------------------------------------------------------
    # 1. Outer Beveled Card Body + Mitered 4-Corner Seams
    # ------------------------------------------------------------------
    outer_m = _rounded_rect_mask(W, H, x0, y0, x1, y1, 24 * S)
    bevel = 22 * S
    inner_m = _rounded_rect_mask(W, H, x0 + bevel, y0 + bevel, x1 - bevel, y1 - bevel, 8 * S)

    body = np.zeros((H, W, 4), dtype=np.uint8)
    body[outer_m > 0] = (*f_base, 255)

    # Top & left bevel brighter, bottom & right bevel darker (authentic STS2 beveled border!)
    top_tri = np.array([[x0, y0], [x1, y0], [x1 - bevel, y0 + bevel], [x0 + bevel, y0 + bevel]], np.int32)
    left_tri = np.array([[x0, y0], [x0 + bevel, y0 + bevel], [x0 + bevel, y1 - bevel], [x0, y1]], np.int32)
    bot_tri = np.array([[x0, y1], [x0 + bevel, y1 - bevel], [x1 - bevel, y1 - bevel], [x1, y1]], np.int32)
    right_tri = np.array([[x1, y0], [x1, y1], [x1 - bevel, y1 - bevel], [x1 - bevel, y0 + bevel]], np.int32)

    bevel_layer = np.zeros((H, W, 4), dtype=np.uint8)
    cv2.fillPoly(bevel_layer, [top_tri], (*f_hi, 190))
    cv2.fillPoly(bevel_layer, [left_tri], (*f_hi, 105))
    cv2.fillPoly(bevel_layer, [bot_tri], (*f_sh, 210))
    cv2.fillPoly(bevel_layer, [right_tri], (*f_sh, 150))
    bevel_layer[outer_m == 0] = 0
    _alpha_blend_into(body, bevel_layer)

    # Crisp diagonal miter crease lines at all 4 corners (signature STS2 card detail!)
    for (p_out, p_in) in [
        ((x0 + 6 * S, y0 + 6 * S), (x0 + bevel, y0 + bevel)),
        ((x1 - 6 * S, y0 + 6 * S), (x1 - bevel, y0 + bevel)),
        ((x0 + 6 * S, y1 - 6 * S), (x0 + bevel, y1 - bevel)),
        ((x1 - 6 * S, y1 - 6 * S), (x1 - bevel, y1 - bevel)),
    ]:
        cv2.line(body, p_out, p_in, (*f_sh, 220), 2 * S, cv2.LINE_AA)

    # Dark charcoal interior description panel
    body[inner_m > 0] = (*box_col, 255)
    # Subtle warm diagonal matte shading inside description box
    yy, xx = np.mgrid[:H, :W]
    diag = np.clip(((xx - x0) / float(card_w) + (yy - y0) / float(card_h)) * 0.5, 0.0, 1.0)
    in_b = inner_m > 0
    shade_mul = 1.08 - 0.18 * diag[in_b]
    body[in_b, :3] = np.clip(body[in_b, :3].astype(np.float32) * shade_mul[:, None], 0, 255).astype(np.uint8)

    # Apply subtle gouache texture across the frame & charcoal box
    ob = outer_m > 0
    body[ob, :3] = np.clip(body[ob, :3].astype(np.float32) + grain[ob, None] * 9.0, 0, 255).astype(np.uint8)

    # Inner dark rim separating colored bevel from dark charcoal panel
    cv2.rectangle(body, (x0 + bevel, y0 + bevel), (x1 - bevel, y1 - bevel), (*ink, 210), 2 * S, cv2.LINE_AA)

    _alpha_blend_into(canvas, body)

    # ------------------------------------------------------------------
    # 2. Card Portrait Window (exact Attack / Skill / Power cutout!)
    # ------------------------------------------------------------------
    px0 = x0 + bevel + 4 * S
    px1 = x1 - bevel - 4 * S
    py0 = y0 + 46 * S
    py1 = y0 + 266 * S
    port_mask = _make_portrait_window_mask(W, H, card_type, px0, py0, px1, py1)

    p_img = Image.open(portrait_path).convert('RGB')
    pw, ph = px1 - px0, py1 - py0
    # Crop-to-fill maintaining aspect ratio cleanly
    src_r = p_img.width / p_img.height
    dst_r = pw / ph
    if src_r > dst_r:
        nw = int(round(p_img.height * dst_r))
        l = (p_img.width - nw) // 2
        p_crop = p_img.crop((l, 0, l + nw, p_img.height))
    else:
        nh = int(round(p_img.width / dst_r))
        t = (p_img.height - nh) // 2
        p_crop = p_img.crop((0, t, p_img.width, t + nh))
    p_res = np.asarray(p_crop.resize((pw, ph), Image.Resampling.LANCZOS), dtype=np.float32)
    # Slightly harmonize contrast & saturation so portrait feels hand-painted onto physical card stock
    lum = 0.299 * p_res[..., 0] + 0.587 * p_res[..., 1] + 0.114 * p_res[..., 2]
    p_res = p_res * 0.88 + lum[..., None] * 0.12
    p_res = np.clip(p_res * 0.96 + 5.0, 0, 255)

    port_layer = np.zeros((H, W, 4), dtype=np.uint8)
    port_layer[py0:py1, px0:px1, :3] = p_res.astype(np.uint8)
    port_layer[..., 3] = port_mask
    # Add light gouache paper tooth over portrait
    pm = port_mask > 0
    port_layer[pm, :3] = np.clip(port_layer[pm, :3].astype(np.float32) + grain[pm, None] * 6.0, 0, 255).astype(np.uint8)
    _alpha_blend_into(canvas, port_layer)

    # ------------------------------------------------------------------
    # 3. Metallic Portrait Border (Attack V / Skill Flat / Power U-Arch)
    # ------------------------------------------------------------------
    border_thick = 11 * S
    dil = cv2.dilate(port_mask, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (border_thick * 2 + 1, border_thick * 2 + 1)))
    border_ring = (dil > 0) & (port_mask == 0)
    # Trim top edge of portrait border (it tucks right under the arched Title Banner!)
    border_ring[:py0 + 6 * S, :] = False

    # Soft cast shadow underneath portrait border onto dark charcoal box
    sh_ring = np.zeros((H, W, 4), dtype=np.uint8)
    sh_m = np.roll(border_ring, 7 * S, axis=0)
    sh_ring[sh_m & (outer_m > 0)] = (18, 12, 20, 145)
    sh_ring = cv2.GaussianBlur(sh_ring, (15, 15), 4.0)
    _alpha_blend_into(canvas, sh_ring)

    border_layer = np.zeros((H, W, 4), dtype=np.uint8)
    border_layer[border_ring] = (*r_main, 255)
    # Vertical metallic sheen along border
    b_ys, b_xs = np.where(border_ring)
    sheen = 0.5 + 0.5 * np.sin((b_xs - px0) / float(max(1, pw)) * math.pi * 2.2)
    for ch in range(3):
        val = r_sh[ch] * (1.0 - sheen) + r_hi[ch] * sheen
        border_layer[b_ys, b_xs, ch] = np.clip(val + grain[b_ys, b_xs] * 8.0, 0, 255).astype(np.uint8)
    # Dark ink outlines on inner and outer portrait border edges
    cnts_in, _ = cv2.findContours(port_mask, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    cv2.drawContours(border_layer, cnts_in, -1, (*ink, 255), 3 * S, cv2.LINE_AA)
    cnts_out, _ = cv2.findContours((dil > 0).astype(np.uint8) * 255, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    cv2.drawContours(border_layer, cnts_out, -1, (*ink, 240), 3 * S, cv2.LINE_AA)
    border_layer[:py0 + 6 * S, :] = 0
    _alpha_blend_into(canvas, border_layer)

    # ------------------------------------------------------------------
    # 4. Center Type Plaque Pill (sitting right at bottom center of portrait!)
    # ------------------------------------------------------------------
    pl_w, pl_h = 84 * S, 30 * S
    pl_y = py1 - 6 * S
    pl_m = _rounded_rect_mask(W, H, cx - pl_w // 2, pl_y - pl_h // 2, cx + pl_w // 2, pl_y + pl_h // 2, 11 * S)
    pl_layer = np.zeros((H, W, 4), dtype=np.uint8)
    pl_layer[pl_m > 0] = (*r_hi, 255)
    # Lower rim shade on plaque
    pl_layer[(pl_m > 0) & (yy > pl_y + 3 * S)] = (*r_sh, 255)
    # Tiny stylized label dash inside plaque
    cv2.line(pl_layer, (cx - 22 * S, pl_y), (cx + 22 * S, pl_y), (58, 46, 46, 210), 4 * S, cv2.LINE_AA)
    cnts_pl, _ = cv2.findContours(pl_m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    cv2.drawContours(pl_layer, cnts_pl, -1, (*ink, 255), 3 * S, cv2.LINE_AA)
    _alpha_blend_into(canvas, pl_layer)

    # ------------------------------------------------------------------
    # 5. Stylized Textless Card Description Bars (lower charcoal box)
    # ------------------------------------------------------------------
    desc_layer = np.zeros((H, W, 4), dtype=np.uint8)
    bar_y0 = py1 + 48 * S
    bar_specs = [
        (0.68, 0),
        (0.80, 34 * S),
        (0.52, 68 * S),
    ]
    for frac, dy in bar_specs:
        hw = int((card_w - 2 * bevel) * 0.44 * frac)
        by = bar_y0 + dy
        cv2.line(desc_layer, (cx - hw, by), (cx + hw, by), (222, 210, 186, 175), 9 * S, cv2.LINE_AA)
    _alpha_blend_into(canvas, desc_layer)

    # ------------------------------------------------------------------
    # 6. Outer Hand-Painted Dark Ink Contour (matching monster brushwork!)
    # ------------------------------------------------------------------
    cnts_card, _ = cv2.findContours(outer_m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    outline_layer = np.zeros((H, W, 4), dtype=np.uint8)
    cv2.drawContours(outline_layer, cnts_card, -1, (*ink, 255), 6 * S, cv2.LINE_AA)
    _alpha_blend_into(canvas, outline_layer)

    # ------------------------------------------------------------------
    # 7. Overhanging Arched Title Banner & Top-Left Class Energy Gem!
    # ------------------------------------------------------------------
    _draw_curved_banner(
        canvas,
        cx=cx,
        y_top=y0 - 4 * S,
        half_w=int(card_w * 0.515),
        bh=56 * S,
        col_main=r_main,
        col_hi=r_hi,
        col_sh=r_sh,
        ink=ink,
    )
    _draw_energy_gem(
        canvas,
        cx=x0 + 18 * S,
        cy=y0 + 18 * S,
        radius=42 * S,
        style=frame_style,
        ink=ink,
    )

    # Downsample cleanly from 2x to 1x
    out = Image.fromarray(canvas, 'RGBA').resize((canvas_w, canvas_h), Image.Resampling.LANCZOS)
    return np.asarray(out, dtype=np.uint8)


def build_all_cards() -> dict[str, np.ndarray]:
    specs = {
        # 3 Held cards in the Ghost Hand
        'card_red':    ('attack', 'ironclad',    'common',   PORTRAITS / 'things_vakuu_casual_swipe.png', 11),
        'card_blue':   ('skill',  'defect',      'uncommon', PORTRAITS / 'things_vakuu_stacked_wall.png', 22),
        'card_purple': ('power',  'necrobinder', 'rare',     PORTRAITS / 'things_vakuu_demon_whisper.png', 33),
        # Deck stack cards
        'deck_front_red':   ('attack', 'ironclad',    'uncommon', PORTRAITS / 'things_vakuu_deck_slam.png', 44),
        'deck_front_slate': ('skill',  'colorless',   'common',   PORTRAITS / 'things_vakuu_throttle_flow.png', 55),
        'deck_fan_green':   ('skill',  'silent',      'uncommon', PORTRAITS / 'things_vakuu_slack_grip.png', 66),
        'deck_fan_gold':    ('power',  'regent',      'rare',     PORTRAITS / 'things_vakuu_feed_vakuu.png', 77),
        'deck_fan_blue':    ('skill',  'defect',      'common',   PORTRAITS / 'things_vakuu_guarded_strike.png', 88),
        'deck_fan_red':     ('attack', 'ironclad',    'common',   PORTRAITS / 'things_vakuu_card_flurry.png', 99),
    }
    cards = {}
    for name, (ctype, fstyle, rarity, ppath, seed) in specs.items():
        arr = render_sts2_card(ctype, fstyle, rarity, ppath, seed=seed)
        Image.fromarray(arr, 'RGBA').save(OUT_CARDS / f'{name}.png')
        cards[name] = arr
        print(f'Rendered STS2 card {name:18s}: {arr.shape[1]}x{arr.shape[0]}')

    # Contact sheet preview
    names = list(specs.keys())
    tw, th = 220, 300
    pad = 12
    cols = 5
    rows = (len(names) + cols - 1) // cols
    sheet = Image.new('RGBA', (cols * tw + (cols + 1) * pad, rows * th + (rows + 1) * pad), (32, 34, 44, 255))
    draw = ImageDraw.Draw(sheet)
    for i, name in enumerate(names):
        r, c = divmod(i, cols)
        im = Image.fromarray(cards[name], 'RGBA').resize((tw, th), Image.Resampling.LANCZOS)
        x = pad + c * (tw + pad)
        y = pad + r * (th + pad)
        sheet.alpha_composite(im, (x, y))
        draw.text((x + 6, y + th - 16), name, fill=(235, 230, 245, 255))
    sheet.save(HERE / 'out' / 'sts2_cards_preview.png')
    print('Saved out/sts2_cards_preview.png')
    return cards


if __name__ == '__main__':
    build_all_cards()
