"""Surgical Part Extraction, Zero-Crack Feather Backing & Hand-Painted Gouache VFX
for ThingsSootSeagull (煤烟海鸥).

Key Craft Highlights:
1. ZERO-CRACK 2-SEGMENT ARTICULATED WINGS (`wing_far_in -> wing_far_out`, `wing_near_in -> wing_near_out`):
   - Splits each wing right at its natural anatomical carpal wrist / scalloped covert arc!
   - Inner arm-wing coverts draw IN FRONT OF extended outer primary feather roots (~65px overlap),
     eliminating every V-notch and crack across `-52 deg .. +28 deg` avian figure-8 wrist bends!
2. CLEAN ARTICULATED JAW (`head -> jaw_lower`) & LIVE `beak_card` PINCH POINT:
   - `jaw_lower` separates the lower yellow-ochre beak mandible + dark mouth-interior trough cleanly
     BEHIND `head` pivoting on exact mouth corner `(356, 496)`.
   - Clamping UP (`r = -15.5 deg`) tucks the lower tip snugly under the upper hook right onto
     `beak_card = (236, 512)` with ZERO dark-mouth bleed; opening WIDE (`r = +26 deg`) reveals a clean
     dark mouth cavity with ZERO cheek-corner crack!
3. SMOOTH TORSO BACK PLUMAGE, NECK COLLAR & LEG/TAIL EXTENSIONS:
   - Reconstructs full dusty-ivory/soot back plumage behind `wing_near_in` on `torso` and full slate-grey
     wing backing behind `head`/`neck` on `wing_far_in`.
   - Separates the tarnished brass luggage tag (`tag_1`) off `leg_r`'s ankle band at exact wire eyelet
     `(666, 924)` with intact closed brass loop for 240Hz pendulum jingle!
4. REFINED MEGA CRIT GOUACHE VFX (`HIDDEN_AT_REST`):
   - Soft-feathered translucent dark charcoal chimney-soot wisps (`soot_puff_1/2`).
   - 3 distinct hand-painted soot-tipped ivory gull feathers (`feather_1/2/3`).
   - Sleek tapered dusty-ivory/amber beak-peck & swoop kinetic smear (`swoop_smear`).
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

SRC = ROOT / 'source_assets' / 'monsters' / 'soot_seagull' / 'soot_seagull_master.png'
PREVIEW_LOCAL = HERE / 'scratch' / 'soot_seagull_parts_preview.png'
PREVIEW_LOCAL.parent.mkdir(parents=True, exist_ok=True)

# Exact measured landmarks on 1200x1200 master canvas (shared with rigdef.py & anims.py!)
ORIGIN = (560.0, 1265.0)
BODY_CENTER = (530.0, 680.0)
NECK_PIVOT = (432.0, 575.0)
HEAD_PIVOT = (405.0, 505.0)
JAW_PIVOT = (356.0, 496.0)
BEAK_CARD_POS = (236.0, 512.0)

WING_FAR_SH = (505.0, 470.0)
WING_FAR_WR = (432.0, 282.0)
WING_NEAR_SH = (538.0, 558.0)
WING_NEAR_WR = (722.0, 330.0)

TAIL_PIVOT = (735.0, 735.0)
TAIL_TIP = (880.0, 752.0)

LEG_L_HIP = (564.0, 834.0)
FOOT_L_ANKLE = (530.0, 916.0)
LEG_R_HIP = (648.0, 822.0)
FOOT_R_ANKLE = (648.0, 926.0)
TAG_PIVOT = (666.0, 924.0)

SOOT_1_POS = (320.0, 540.0)
SOOT_2_POS = (350.0, 580.0)
FEATHER_1_POS = (460.0, 540.0)
FEATHER_2_POS = (520.0, 560.0)
FEATHER_3_POS = (490.0, 600.0)
SMEAR_POS = (185.0, 515.0)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 0.75) -> np.ndarray:
    out = src_rgba.copy()
    if feather_px > 0:
        mf = cv2.GaussianBlur(mask_u8.astype(np.float32) / 255.0, (0, 0), feather_px)
    else:
        mf = mask_u8.astype(np.float32) / 255.0
    out[..., 3] = np.clip(out[..., 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
    return out


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    """Porter-Duff src-over-dst for RGBA uint8 arrays of identical shape."""
    da = dst[..., 3:4].astype(np.float32) / 255.0
    sa = src[..., 3:4].astype(np.float32) / 255.0
    oa = sa + da * (1.0 - sa)
    out_rgb = (src[..., :3].astype(np.float32) * sa + dst[..., :3].astype(np.float32) * da * (1.0 - sa)) / np.maximum(oa, 1e-6)
    out = np.zeros_like(dst)
    out[..., :3] = np.clip(np.round(out_rgb), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(np.round(oa[..., 0] * 255.0), 0, 255).astype(np.uint8)
    return out


def add_gouache_grain(rgba: np.ndarray, seed: int = 42, strength: float = 4.0) -> np.ndarray:
    """Subtle Mega Crit dry-brush mottled grain inside opaque pixels."""
    out = rgba.astype(np.float32)
    h, w = out.shape[:2]
    ys, xs = np.where(out[..., 3] > 20)
    if len(xs) == 0:
        return rgba
    y0, y1 = max(0, int(ys.min()) - 2), min(h, int(ys.max()) + 3)
    x0, x1 = max(0, int(xs.min()) - 2), min(w, int(xs.max()) + 3)
    sh, sw = y1 - y0, x1 - x0
    rng = np.random.default_rng(seed)
    n1 = rng.normal(0.0, strength, size=(max(2, sh // 4), max(2, sw // 4))).astype(np.float32)
    n1 = cv2.resize(n1, (sw, sh), interpolation=cv2.INTER_CUBIC)
    n2 = rng.normal(0.0, strength * 0.55, size=(sh, sw)).astype(np.float32)
    n2 = cv2.GaussianBlur(n2, (0, 0), 0.8)
    g = n1 + n2
    m = out[y0:y1, x0:x1, 3] > 20
    for c in range(3):
        ch = out[y0:y1, x0:x1, c]
        ch[m] = np.clip(ch[m] + g[m], 0.0, 255.0)
    return np.clip(np.round(out), 0, 255).astype(np.uint8)


def save_cropped(name: str, rgba: np.ndarray, meta: dict, pad: int = 8) -> None:
    ys, xs = np.where(rgba[..., 3] > 6)
    if len(xs) == 0:
        raise RuntimeError(f'Part {name} is empty!')
    h, w = rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + 1 + pad)
    y1 = min(h, int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS / f'{name}.png')
    meta[name] = {'x': x0, 'y': y0, 'w': x1 - x0, 'h': y1 - y0}
    print(f'  part {name:16s}: box=({x0:4d},{y0:4d}) size={x1-x0:4d}x{y1-y0:4d}')


def make_ground_shadow(W: int = 1200, H: int = 1320) -> np.ndarray:
    """Soft subtle elevated shadow ellipse centered at ORIGIN = (560, 1265)."""
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = ORIGIN[0], ORIGIN[1], 215.0, 22.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.where(d2 < 2.2, np.exp(-2.25 * d2) * 110.0, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 20
    out[..., 1] = 22
    out[..., 2] = 28
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def make_soot_puff(W: int, H: int, cx: float, cy: float, variant: int = 0) -> np.ndarray:
    """Soft-feathered translucent sweeping chimney-ash & soot gale billow (`alpha <= 0.56` in animations!).
    Sweeping directional ash-grey & dark charcoal wind curls (NO dark donut hole!) so it reads crisply
    as a smoky locomotive soot gust against BOTH dark & bright combat backdrops."""
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    if variant == 0:
        # Sweeping forward-left chimney-ash gale plume with curled front crest & wind-stretched tail
        # 1. Outer soft warm-ash billow envelope
        d.polygon([
            (cx + 104, cy + 8), (cx + 56, cy - 34), (cx - 12, cy - 58),
            (cx - 76, cy - 50), (cx - 114, cy - 8), (cx - 96, cy + 40),
            (cx - 32, cy + 58), (cx + 44, cy + 40), (cx + 96, cy + 22),
        ], fill=(122, 120, 114, 148))
        # 2. Mid swirling slate-soot wind body (asymmetric crescent, NOT hollow ring!)
        d.polygon([
            (cx + 72, cy + 6), (cx + 26, cy - 26), (cx - 24, cy - 42),
            (cx - 80, cy - 28), (cx - 96, cy + 6), (cx - 70, cy + 38),
            (cx - 8, cy + 40), (cx + 50, cy + 24),
        ], fill=(72, 74, 76, 198))
        # 3. Deep charcoal soot-streak core tucked along lower-front curl
        d.polygon([
            (cx + 28, cy + 16), (cx - 14, cy - 6), (cx - 64, cy - 10),
            (cx - 78, cy + 14), (cx - 46, cy + 34), (cx + 10, cy + 30),
        ], fill=(38, 40, 44, 218))
        # 4. Lit dusty-ash top wind-curl ribbon (gives immediate 2D Mega Crit painterly puff readability!)
        d.polygon([
            (cx + 46, cy - 22), (cx - 6, cy - 46), (cx - 62, cy - 40),
            (cx - 94, cy - 10), (cx - 70, cy - 16), (cx - 16, cy - 24),
            (cx + 28, cy - 10),
        ], fill=(176, 172, 160, 186))
        # 5. Secondary inner ash-wisp curl inside the plume heart
        d.polygon([
            (cx + 12, cy - 14), (cx - 34, cy - 22), (cx - 58, cy - 2),
            (cx - 32, cy + 2), (cx + 8, cy - 2),
        ], fill=(144, 140, 132, 152))
        # 6. Sweeping trailing wind-tail wisps
        d.polygon([
            (cx + 68, cy - 16), (cx + 122, cy - 32), (cx + 136, cy - 18),
            (cx + 96, cy - 2),
        ], fill=(138, 136, 128, 142))
    else:
        # Secondary double-curl swirling ash-soot gust
        d.polygon([
            (cx + 96, cy + 24), (cx + 58, cy - 24), (cx + 2, cy - 54),
            (cx - 66, cy - 52), (cx - 108, cy - 10), (cx - 88, cy + 40),
            (cx - 28, cy + 56), (cx + 44, cy + 46),
        ], fill=(126, 124, 116, 144))
        d.polygon([
            (cx + 62, cy + 16), (cx + 28, cy - 18), (cx - 18, cy - 40),
            (cx - 74, cy - 30), (cx - 90, cy + 4), (cx - 60, cy + 36),
            (cx + 6, cy + 38),
        ], fill=(70, 72, 76, 196))
        d.polygon([
            (cx + 18, cy + 16), (cx - 22, cy - 8), (cx - 64, cy - 4),
            (cx - 68, cy + 20), (cx - 28, cy + 34),
        ], fill=(36, 38, 42, 214))
        d.polygon([
            (cx + 32, cy - 24), (cx - 18, cy - 44), (cx - 68, cy - 36),
            (cx - 90, cy - 6), (cx - 62, cy - 16), (cx - 12, cy - 22),
        ], fill=(172, 168, 156, 182))
        d.polygon([
            (cx - 12, cy - 10), (cx - 46, cy - 14), (cx - 56, cy + 8),
            (cx - 24, cy + 8),
        ], fill=(138, 134, 126, 148))
        d.polygon([
            (cx + 64, cy + 14), (cx + 118, cy + 26), (cx + 128, cy + 8),
            (cx + 82, cy - 2),
        ], fill=(132, 130, 122, 138))

    arr = np.array(im, dtype=np.float32)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (0, 0), 4.2)
    for c in range(3):
        arr[..., c] = cv2.GaussianBlur(arr[..., c], (0, 0), 2.2)

    ys, xs = np.where(arr[..., 3] > 2.0)
    if len(xs) > 0:
        rng = np.random.default_rng(317 + variant * 53)
        y0, y1 = max(0, int(ys.min()) - 4), min(H, int(ys.max()) + 5)
        x0, x1 = max(0, int(xs.min()) - 4), min(W, int(xs.max()) + 5)
        h_s, w_s = y1 - y0, x1 - x0
        n_m = rng.uniform(0.80, 1.16, size=(max(2, h_s // 6), max(2, w_s // 6))).astype(np.float32)
        n_m = cv2.resize(n_m, (w_s, h_s), interpolation=cv2.INTER_CUBIC)
        n_m = cv2.GaussianBlur(n_m, (0, 0), 2.2)
        arr[y0:y1, x0:x1, 3] = np.clip(arr[y0:y1, x0:x1, 3] * n_m, 0.0, 232.0)

    # Crisp chimney-soot cinders & warm ash specks swept inside the gust
    out_pil = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGBA')
    sd = ImageDraw.Draw(out_pil)
    rng2 = np.random.default_rng(809 + variant * 71)
    for idx_c in range(26):
        ang = rng2.uniform(0, 2.0 * math.pi)
        rad = rng2.uniform(16.0, 108.0)
        sx = cx + rad * math.cos(ang)
        sy = cy + rad * 0.56 * math.sin(ang)
        r_dot = rng2.uniform(1.8, 3.8)
        if idx_c % 2 == 0:
            col_c = (186, 180, 166, int(rng2.integers(145, 215)))
        else:
            col_c = (28, 30, 34, int(rng2.integers(165, 225)))
        sd.ellipse([sx - r_dot, sy - r_dot, sx + r_dot, sy + r_dot], fill=col_c)
    return np.array(out_pil, dtype=np.uint8)


def make_gull_feather(W: int, H: int, cx: float, cy: float, variant: int = 0) -> np.ndarray:
    """Hand-painted Mega Crit soot-tipped dusty-ivory gull feather (4x supersampled!)."""
    px0, py0 = int(cx) - 56, int(cy) - 56
    pw, ph = 112, 112
    S = 4
    lcx = (cx - px0) * S
    lcy = (cy - py0) * S

    im_hi = Image.new('RGBA', (pw * S, ph * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im_hi)

    # Distinct curve & angle per feather variant (crisp bold scale so feathers read cleanly at combat distance!)
    rot_deg = [-28.0, 18.0, -56.0][variant % 3]
    scale = [1.22, 1.08, 1.14][variant % 3]
    curve = [4.5, -5.0, 3.2][variant % 3]
    ca, sa = math.cos(math.radians(rot_deg)), math.sin(math.radians(rot_deg))

    def fpt(u: float, v: float) -> tuple[float, float]:
        # Local feather coordinates: u along shaft (-38..+42), v perpendicular
        vb = v + curve * ((u / 40.0) ** 2)
        ux = u * scale
        vy = vb * scale
        return (lcx + (ux * ca - vy * sa) * S, lcy + (ux * sa + vy * ca) * S)

    # 1. Outer crisp dark contour (matching master gull's subtle thin dark local-color edge)
    vane_out = [
        fpt(-30, -1.5), fpt(-18, -7.5), fpt(-2, -11.5), fpt(8, -11.0),
        fpt(12, -7.0), fpt(16, -11.5), fpt(28, -9.8), fpt(41, -3.5),
        fpt(44, 0.5), fpt(38, 6.5), fpt(24, 10.5), fpt(6, 10.2),
        fpt(1, 6.2), fpt(-3, 10.4), fpt(-18, 8.2), fpt(-30, 2.0),
    ]
    d.polygon(vane_out, fill=(52, 54, 52, 255))

    # 2. Dusty-ivory feather vane base
    vane_in = [
        fpt(-28, -0.8), fpt(-16, -6.0), fpt(-2, -9.5), fpt(7, -9.2),
        fpt(11.5, -5.5), fpt(15.5, -9.4), fpt(27, -7.8), fpt(38, -2.5),
        fpt(41, 0.5), fpt(36, 5.2), fpt(23, 8.6), fpt(6.5, 8.4),
        fpt(1.5, 4.6), fpt(-2.5, 8.4), fpt(-17, 6.6), fpt(-28, 1.0),
    ]
    d.polygon(vane_in, fill=(202, 194, 174, 255))

    # 3. Lower-half warm shadow gouache block
    shadow_half = [
        fpt(-26, 0.5), fpt(38, 0.5), fpt(35, 5.0), fpt(22, 8.2),
        fpt(6.5, 8.0), fpt(1.5, 4.4), fpt(-2.5, 8.0), fpt(-16, 6.2),
    ]
    d.polygon(shadow_half, fill=(166, 160, 146, 255))

    # 4. Slate-grey mid transition band + charcoal soot-dipped tip!
    slate_tip = [
        fpt(14, -8.8), fpt(27, -7.8), fpt(38, -2.5), fpt(41, 0.5),
        fpt(36, 5.2), fpt(23, 8.6), fpt(12, 8.2), fpt(16, 1.5),
    ]
    d.polygon(slate_tip, fill=(96, 104, 110, 255))

    soot_tip = [
        fpt(24, -7.6), fpt(38, -2.5), fpt(41, 0.5), fpt(36, 5.2),
        fpt(24, 8.0), fpt(28, 1.0),
    ]
    d.polygon(soot_tip, fill=(46, 50, 53, 255))

    # 5. Slender quill shaft extending cleanly out the base
    quill = [
        fpt(-40, -1.6), fpt(32, -1.0), fpt(32, 1.0), fpt(-40, 1.6),
    ]
    d.polygon(quill, fill=(118, 110, 96, 255))
    quill_hi = [
        fpt(-38, -1.1), fpt(20, -0.6), fpt(20, 0.1), fpt(-38, 0.1),
    ]
    d.polygon(quill_hi, fill=(224, 218, 202, 255))

    patch = np.array(im_hi.resize((pw, ph), Image.LANCZOS), dtype=np.uint8)
    patch = add_gouache_grain(patch, seed=401 + variant * 19, strength=3.2)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[py0:py0 + ph, px0:px0 + pw] = patch
    return out


def make_swoop_smear(W: int, H: int) -> np.ndarray:
    """Sleek, refined, translucent dusty-ivory & warm beak-amber crescent kinetic slash smear!
    Centered cleanly out in front of the beak around SMEAR_POS = (185, 515) (curvature center (295, 515), r=112px).
    Used with ADDITIVE blend at slot alpha <= 0.60 during snatch & attack hits!"""
    cx, cy = SMEAR_POS[0] + 112.0, SMEAR_POS[1]

    def ribbon_pts(n_pts: int, a0: float, a1: float, r_outer: float, thick: float, skew: float = 0.72):
        out_p, in_p = [], []
        for i in range(n_pts + 1):
            u = i / n_pts
            ang = math.radians(a0 + (a1 - a0) * u)
            ca, sa = math.cos(ang), math.sin(ang)
            env = (math.sin(u * math.pi) ** 1.15) * (0.16 + 0.84 * (u ** skew))
            th = max(1.0, thick * env)
            out_p.append((cx + r_outer * ca, cy + r_outer * sa))
            in_p.append((cx + (r_outer - th) * ca, cy + (r_outer - th) * sa))
        return out_p + in_p[::-1]

    # Layer 1: Soft translucent ivory-slate air-wake
    wake_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wake_im)
    wd.polygon(ribbon_pts(20, 114.0, 248.0, 134.0, 40.0, skew=0.62), fill=(214, 218, 224, 168))
    wd.polygon(ribbon_pts(18, 122.0, 246.0, 130.0, 26.0, skew=0.70), fill=(248, 214, 136, 216))
    wake_arr = np.array(wake_im, dtype=np.float32)
    wake_arr[..., 3] = cv2.GaussianBlur(wake_arr[..., 3], (0, 0), 2.2)
    for c in range(3):
        wake_arr[..., c] = cv2.GaussianBlur(wake_arr[..., c], (0, 0), 1.2)

    # Layer 2: Crisp slender warm-ivory & beak-ochre leading edge + fine speed streaks
    sharp_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sharp_im)
    sd.polygon(ribbon_pts(18, 128.0, 244.0, 128.0, 17.5, skew=0.76), fill=(255, 228, 156, 242))
    sd.polygon(ribbon_pts(16, 142.0, 242.0, 127.0, 9.0, skew=0.82), fill=(255, 252, 236, 252))
    sd.polygon(ribbon_pts(14, 126.0, 224.0, 102.0, 6.8, skew=0.58), fill=(236, 238, 240, 192))

    # Fine wind-feather speed needles trailing off the swoop crescent
    needles = [
        (142.0, 130.0, -4.0, 20.0, 1.8, (244, 214, 148, 195)),
        (168.0, 134.0, -2.0, 26.0, 2.1, (255, 246, 218, 224)),
        (192.0, 134.0, +2.0, 28.0, 2.1, (252, 232, 178, 228)),
        (218.0, 129.0, +4.0, 22.0, 1.8, (238, 198, 120, 202)),
        (178.0, 94.0,  -4.0, 16.0, 1.5, (226, 222, 208, 164)),
    ]
    for ad, rad_f, tilt, L, hw, col in needles:
        ar = math.radians(ad)
        sx = cx + rad_f * math.cos(ar)
        sy = cy + rad_f * math.sin(ar)
        tar = math.radians(ad + 90.0 + tilt)
        ca, sa = math.cos(tar), math.sin(tar)
        nx, ny = -sa, ca
        sd.polygon([
            (sx + L * ca, sy + L * sa),
            (sx + 0.1 * L * ca + hw * nx, sy + 0.1 * L * sa + hw * ny),
            (sx - 0.62 * L * ca, sy - 0.62 * L * sa),
            (sx - 0.1 * L * ca - hw * nx, sy - 0.1 * L * sa - hw * ny),
        ], fill=col)

    out_pil = Image.fromarray(np.clip(wake_arr, 0, 255).astype(np.uint8), 'RGBA')
    out_pil.alpha_composite(sharp_im)
    return np.array(out_pil, dtype=np.uint8)


def main() -> None:
    src_pil = Image.open(SRC).convert('RGBA')
    src = np.array(src_pil, dtype=np.uint8)
    H, W = src.shape[:2]
    assert (W, H) == (1200, 1200), f'Unexpected master size: {W}x{H}'

    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # Convenience RGB float views for color-aware edge refinement
    r_f = src[..., 0].astype(np.float32)
    g_f = src[..., 1].astype(np.float32)
    b_f = src[..., 2].astype(np.float32)
    a_f = src[..., 3].astype(np.float32)
    yy, xx = np.mgrid[0:H, 0:W]

    # =========================================================================
    # 1. GROUND SHADOW (on taller virtual canvas centered at ORIGIN=(560,1265))
    # =========================================================================
    shadow_im = make_ground_shadow(W=1200, H=1320)
    save_cropped('ground_shadow', shadow_im, meta, pad=6)

    # =========================================================================
    # 2. ARTICULATED LOWER JAW (`jaw_lower`, pivot JAW_PIVOT=(356, 496))
    # =========================================================================
    # Cut lower yellow mandible + lower dark mouth trough; add rounded hinge backing behind (356,496)
    m_jaw = poly_mask((H, W), [
        (372, 492), (350, 494), (314, 505), (272, 522), (236, 540),
        (198, 550), (198, 578), (272, 580), (314, 554), (352, 522),
        (376, 506),
    ])
    # Exclude the upper beak's hooked tip on the far left (x < 205, y < 553)
    m_upper_hook_excl = poly_mask((H, W), [
        (165, 480), (218, 480), (214, 528), (198, 551), (165, 560),
    ])
    m_jaw[m_upper_hook_excl > 0] = 0
    jaw_cut = feather_cut(src, m_jaw, feather_px=0.65)

    # Paint smooth dark mouth-interior backing + rounded cheek-hinge extension behind jaw_cut
    jaw_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    jd = ImageDraw.Draw(jaw_back_pil)
    # Dark warm olive mouth trough curving cleanly inside the lower mandible + behind hinge (356, 496)
    jd.polygon([
        (376, 493), (350, 492), (312, 502), (272, 519), (238, 537),
        (214, 548), (222, 556), (262, 544), (318, 520), (362, 512),
        (380, 506),
    ], fill=(54, 52, 28, 255))
    # Warm ochre-olive jaw root plug around hinge so wide-open (+26 deg) shows ZERO seam gap!
    jd.ellipse([342, 486, 382, 518], fill=(92, 78, 42, 255))
    jd.ellipse([346, 490, 376, 514], fill=(124, 102, 54, 255))
    jaw_back = add_gouache_grain(np.array(jaw_back_pil, dtype=np.uint8), seed=101, strength=2.5)
    # Soft feather outer rim of jaw_back slightly
    jaw_back[..., 3] = np.clip(cv2.GaussianBlur(jaw_back[..., 3].astype(np.float32), (0, 0), 0.7), 0, 255).astype(np.uint8)
    jaw_im = alpha_over(jaw_back, jaw_cut)
    parts_saved['jaw_lower'] = jaw_im
    save_cropped('jaw_lower', jaw_im, meta, pad=8)

    # =========================================================================
    # 3. HEAD (`head`, pivot HEAD_PIVOT=(405, 505) — crown, deadpan eyes, upper hooked beak)
    # =========================================================================
    m_head = poly_mask((H, W), [
        (165, 460), (245, 420), (280, 390), (335, 344), (425, 346),
        (488, 375), (496, 435), (476, 472), (476, 520), (452, 546),
        (408, 550), (366, 536), (360, 512), (376, 498), (356, 493),
        (308, 494), (265, 502), (228, 514), (204, 536), (190, 558),
        (170, 556),
    ])
    # Color-smart removal of slate-blue far wing behind the wispy black crown hair tufts!
    # Far wing slate-blue has (b_f - r_f) >= 2.0 and r_f in [65..135]; black hair wisps have r_f < 65; ivory has r_f > b_f + 4
    in_crown_overlap = (xx >= 415) & (xx <= 505) & (yy >= 340) & (yy <= 525)
    is_slate_far_wing = (
        in_crown_overlap
        & ((b_f - r_f) >= 1.5)
        & (r_f >= 60.0)
        & (r_f <= 145.0)
        & (g_f >= 68.0)
    )
    # Also exclude pure slate-grey near the upper-left behind the forehead (x in 305..365, y < 375)
    is_slate_top = (xx >= 300) & (xx <= 450) & (yy >= 335) & (yy <= 385) & ((b_f - r_f) >= 2.0) & (r_f >= 75.0)
    m_head[is_slate_far_wing | is_slate_top] = 0
    # Smoothly clean any 1px slate fringe left next to black wisps
    m_head = cv2.morphologyEx(m_head, cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))

    # Feather neck-cheek transition gently along bottom (y = 528..552) so head melts onto `neck`!
    head_im = feather_cut(src, m_head, feather_px=0.65)
    bot_fade = np.clip((550.0 - yy.astype(np.float32)) / 20.0, 0.0, 1.0)
    in_throat = (xx >= 358) & (xx <= 478) & (yy >= 528)
    head_im[..., 3] = np.where(in_throat, np.round(head_im[..., 3] * bot_fade), head_im[..., 3]).astype(np.uint8)
    parts_saved['head'] = head_im
    save_cropped('head', head_im, meta, pad=8)

    # =========================================================================
    # 4. NECK (`neck`, pivot NECK_PIVOT=(432, 575) — feathered neck ruff bridging torso & head!)
    # =========================================================================
    m_neck = poly_mask((H, W), [
        (345, 515), (378, 502), (470, 502), (492, 542), (496, 588),
        (468, 626), (392, 632), (324, 608), (322, 560),
    ])
    # Remove any far-wing slate pixels at top-right of neck
    m_neck[(xx >= 460) & (yy <= 540) & ((b_f - r_f) >= 2.0) & (r_f < 140.0)] = 0
    neck_cut = feather_cut(src, m_neck, feather_px=1.0)

    # Paint clean rounded dusty-ivory neck extension UP behind `head` (y = 468..545) so head tilts NEVER expose a neck gap!
    neck_ext_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    nd = ImageDraw.Draw(neck_ext_pil)
    nd.ellipse([364, 466, 466, 558], fill=(186, 178, 160, 255))
    nd.polygon([
        (366, 502), (462, 502), (484, 582),
        (456, 616), (382, 616), (344, 578),
    ], fill=(186, 178, 160, 255))
    # Subtle lower throat shadow & soot smudge on extension matching gull plumage
    nd.polygon([
        (356, 514), (402, 510), (414, 562), (376, 576), (346, 554),
    ], fill=(158, 152, 138, 255))
    nd.polygon([
        (430, 492), (466, 512), (478, 572), (442, 594), (420, 542),
    ], fill=(168, 162, 146, 255))
    neck_ext = add_gouache_grain(np.array(neck_ext_pil, dtype=np.uint8), seed=107, strength=3.5)
    neck_ext[..., 3] = np.clip(cv2.GaussianBlur(neck_ext[..., 3].astype(np.float32), (0, 0), 1.4), 0, 255).astype(np.uint8)
    neck_im = alpha_over(neck_ext, neck_cut)
    # Softly feather bottom edge (y = 600..632) so neck ruff blends seamlessly over torso chest!
    neck_bot = np.clip((632.0 - yy.astype(np.float32)) / 26.0, 0.0, 1.0)
    neck_im[..., 3] = np.where(yy >= 604, np.round(neck_im[..., 3] * neck_bot), neck_im[..., 3]).astype(np.uint8)
    parts_saved['neck'] = neck_im
    save_cropped('neck', neck_im, meta, pad=8)

    # =========================================================================
    # 5. NEAR WING (`wing_near_in` + `wing_near_out` — 2-Segment Avian Figure-8 Wing!)
    # =========================================================================
    # Full near-wing silhouette mask
    m_near_all = poly_mask((H, W), [
        (490, 568), (532, 522), (595, 458), (658, 345), (702, 286),
        (768, 252), (868, 198), (1055, 118), (1068, 165), (1062, 232),
        (1000, 320), (928, 405), (840, 478), (770, 558), (732, 622),
        (686, 658), (642, 652), (592, 624), (548, 610), (504, 598),
        (482, 582),
    ])

    # Clean scalloped covert wrist dividing line curving naturally through wrist (722, 330)!
    # Everything LEFT of this boundary belongs to `wing_near_in` (inner arm + scalloped slate coverts)
    m_near_in_region = poly_mask((H, W), [
        (468, 560), (528, 512), (590, 450), (654, 338), (702, 280),
        (742, 288), (756, 332), (746, 378), (758, 412), (734, 458),
        (740, 496), (710, 540), (708, 588), (684, 658), (636, 654),
        (586, 624), (536, 608), (478, 595),
    ])
    m_near_in = cv2.bitwise_and(m_near_all, m_near_in_region)
    wing_near_in_cut = feather_cut(src, m_near_in, feather_px=0.65)

    # Paint clean feathered ivory/warm-grey shoulder-root backing on `wing_near_in` around (510..565, 540..612)
    # so big wingbeats NEVER show a sharp cut shoulder edge over `torso`!
    wn_sh_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wsd = ImageDraw.Draw(wn_sh_pil)
    wsd.polygon([
        (492, 576), (526, 534), (562, 526), (582, 578), (546, 608), (502, 598),
    ], fill=(196, 189, 170, 255))
    wsd.polygon([
        (524, 554), (562, 544), (588, 586), (558, 606), (524, 594),
    ], fill=(176, 170, 154, 255))
    # Rounded ivory carpal wrist knob right at (716, 308) so wrist folds smoothly!
    wsd.ellipse([700, 290, 742, 332], fill=(192, 188, 172, 255))
    wsd.ellipse([706, 298, 744, 342], fill=(104, 112, 118, 255))
    wn_sh_arr = add_gouache_grain(np.array(wn_sh_pil, dtype=np.uint8), seed=113, strength=3.0)
    wn_sh_arr[..., 3] = np.clip(cv2.GaussianBlur(wn_sh_arr[..., 3].astype(np.float32), (0, 0), 1.8), 0, 255).astype(np.uint8)
    wing_near_in_im = alpha_over(wn_sh_arr, wing_near_in_cut)

    # Softly feather ONLY the inner shoulder insertion edge (x < 528, y > 542) so it merges into torso plumage!
    d_sh = np.hypot(xx - 548.0, yy - 562.0)
    in_sh_tip = (xx < 532) & (yy > 538)
    sh_fade = np.clip((68.0 - d_sh) / 22.0, 0.0, 1.0)
    wing_near_in_im[..., 3] = np.where(
        in_sh_tip, np.round(wing_near_in_im[..., 3] * sh_fade), wing_near_in_im[..., 3]
    ).astype(np.uint8)
    parts_saved['wing_near_in'] = wing_near_in_im
    save_cropped('wing_near_in', wing_near_in_im, meta, pad=8)

    # Outer near wing (`wing_near_out`, pivot WING_NEAR_WR=(722, 330)):
    # Includes ALL outer primary fan + outer slate coverts + outer ivory leading edge,
    # PLUS ~65px of overlapping slate/charcoal feather-base backing tucked BEHIND `wing_near_in`!
    m_near_out_region = poly_mask((H, W), [
        (704, 286), (768, 250), (870, 195), (1062, 115), (1070, 236),
        (930, 412), (842, 484), (770, 565), (722, 622), (682, 610),
        (696, 540), (720, 480), (726, 405), (722, 338), (694, 304),
    ])
    m_near_out = cv2.bitwise_and(m_near_all, m_near_out_region)
    wing_near_out_cut = feather_cut(src, m_near_out, feather_px=0.65)

    # Paint tucked feather root backing behind the wrist (tapered inward so -46 deg fold NEVER pokes
    # past the forearm leading edge, while +14 deg downstroke flex stays 100% notch-free!)
    wno_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wb = ImageDraw.Draw(wno_back_pil)
    # Bright ivory carpal leading-edge bridge curving smoothly around pivot (722, 330)
    wb.polygon([
        (692, 326), (708, 294), (754, 274), (770, 296), (734, 328), (700, 342),
    ], fill=(198, 194, 178, 255))
    # Slate-grey outer covert root fan tucked cleanly inside wrist (staying right of x=686 below y=450!)
    wb.polygon([
        (686, 354), (702, 308), (754, 296), (776, 386), (758, 496),
        (724, 588), (694, 574), (688, 456),
    ], fill=(96, 104, 110, 255))
    # Dark-slate lower primary root fan shadow
    wb.polygon([
        (692, 476), (758, 466), (766, 558), (722, 608), (692, 586),
    ], fill=(56, 61, 64, 255))
    for fy in (348, 396, 444, 492, 542):
        wb.line([(692, fy + 8), (756, fy - 10)], fill=(72, 78, 84, 255), width=3)
    wno_back = add_gouache_grain(np.array(wno_back_pil, dtype=np.uint8), seed=127, strength=3.5)
    wno_back[..., 3] = np.clip(cv2.GaussianBlur(wno_back[..., 3].astype(np.float32), (0, 0), 1.1), 0, 255).astype(np.uint8)
    wing_near_out_im = alpha_over(wno_back, wing_near_out_cut)
    parts_saved['wing_near_out'] = wing_near_out_im
    save_cropped('wing_near_out', wing_near_out_im, meta, pad=8)

    # =========================================================================
    # 6. FAR WING (`wing_far_in` + `wing_far_out`, BEHIND torso/neck/head!)
    # =========================================================================
    m_far_all = poly_mask((H, W), [
        (320, 320), (318, 256), (376, 200), (476, 148), (558, 114),
        (618, 146), (602, 232), (574, 304), (566, 344), (596, 410),
        (596, 480), (546, 526), (470, 528), (446, 462), (434, 380),
        (356, 352),
    ])
    # Exclude the head silhouette & ruffled crown tufts from far wing pixels so no double-head ghosting!
    m_head_body_excl = poly_mask((H, W), [
        (290, 354), (420, 354), (468, 384), (472, 448), (476, 514),
        (450, 540), (320, 540),
    ])
    # Exclude near wing's leading edge encroaching around x > 558, y > 432
    m_near_edge_excl = poly_mask((H, W), [
        (592, 446), (620, 446), (620, 540), (512, 540), (540, 510),
    ])

    # Split far wing cleanly along scalloped slate-grey covert boundary around wrist (432, 282)!
    m_far_out_region = poly_mask((H, W), [
        (380, 212), (472, 145), (560, 114), (620, 146), (604, 236),
        (572, 314), (520, 344), (470, 316), (454, 256), (432, 206),
    ])
    m_far_out = cv2.bitwise_and(m_far_all, m_far_out_region)
    # Keep dark primaries cleanly (exclude slate coverts where R>82 & B>92 & x < 476 & y > 200)
    is_far_covert = (xx < 478) & (yy > 198) & (r_f > 76.0) & (b_f > 88.0)
    m_far_out[is_far_covert] = 0
    wing_far_out_cut = feather_cut(src, m_far_out, feather_px=0.65)

    # Paint ~65px extended dark-charcoal primary roots tucked behind `wing_far_in`'s slate coverts!
    wfo_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wfb = ImageDraw.Draw(wfo_back_pil)
    wfb.polygon([
        (382, 256), (446, 204), (528, 224), (544, 308), (484, 350), (412, 336), (376, 294),
    ], fill=(50, 54, 58, 255))
    wfb.polygon([
        (408, 240), (464, 198), (534, 214), (518, 284), (448, 304), (402, 278),
    ], fill=(64, 69, 73, 255))
    for k in range(4):
        wfb.line([(394 + k * 24, 318), (496 + k * 14, 224 + k * 16)], fill=(38, 42, 44, 255), width=3)
    wfo_back = add_gouache_grain(np.array(wfo_back_pil, dtype=np.uint8), seed=131, strength=3.2)
    wfo_back[..., 3] = np.clip(cv2.GaussianBlur(wfo_back[..., 3].astype(np.float32), (0, 0), 1.0), 0, 255).astype(np.uint8)
    wing_far_out_im = alpha_over(wfo_back, wing_far_out_cut)
    parts_saved['wing_far_out'] = wing_far_out_im
    save_cropped('wing_far_out', wing_far_out_im, meta, pad=8)

    # Inner far wing (`wing_far_in`, pivot WING_FAR_SH=(505, 470)):
    # Keeps all slate-grey inner coverts + paints continuous slate backing behind head/neck down to (570, 545)!
    m_far_in_region = poly_mask((H, W), [
        (318, 326), (316, 250), (378, 198), (448, 192), (482, 222),
        (478, 272), (512, 312), (558, 344), (596, 408), (596, 476),
        (548, 532), (468, 532), (432, 456), (408, 372),
    ])
    m_far_in = cv2.bitwise_and(m_far_all, m_far_in_region)
    m_far_in[m_head_body_excl > 0] = 0
    m_far_in[m_near_edge_excl > 0] = 0
    # Exclude pure dark charcoal primaries poking above the scalloped slate coverts!
    is_dark_far_prim = (yy < 312) & (xx > 440) & (r_f < 72.0) & (b_f < 82.0)
    m_far_in[is_dark_far_prim] = 0
    wing_far_in_cut = feather_cut(src, m_far_in, feather_px=0.70)

    # Paint solid slate-grey arm-wing backing behind the head/neck & shoulder down to (578, 548)
    wfi_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wib = ImageDraw.Draw(wfi_back_pil)
    wib.polygon([
        (376, 336), (452, 322), (532, 356), (576, 434), (574, 530),
        (518, 552), (454, 528), (404, 444), (368, 378),
    ], fill=(92, 99, 105, 255))
    wib.polygon([
        (414, 360), (492, 368), (546, 434), (548, 518), (484, 526), (428, 452),
    ], fill=(78, 85, 92, 255))
    wib.polygon([
        (356, 316), (420, 294), (476, 336), (466, 386), (394, 372),
    ], fill=(104, 112, 118, 255))
    wfi_back = add_gouache_grain(np.array(wfi_back_pil, dtype=np.uint8), seed=139, strength=3.4)
    wfi_back[..., 3] = np.clip(cv2.GaussianBlur(wfi_back[..., 3].astype(np.float32), (0, 0), 1.1), 0, 255).astype(np.uint8)
    wing_far_in_im = alpha_over(wfi_back, wing_far_in_cut)
    parts_saved['wing_far_in'] = wing_far_in_im
    save_cropped('wing_far_in', wing_far_in_im, meta, pad=8)

    # =========================================================================
    # 7. TAIL (`tail`, pivot TAIL_PIVOT=(735, 735), behind torso rump!)
    # =========================================================================
    m_tail = poly_mask((H, W), [
        (706, 682), (776, 672), (966, 666), (1048, 680), (1048, 766),
        (962, 838), (850, 874), (776, 868), (722, 816), (696, 768),
    ])
    tail_cut = feather_cut(src, m_tail, feather_px=0.65)
    # Paint ~55px tail-root rump extension behind torso (672..765, 690..802)
    tail_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    td = ImageDraw.Draw(tail_back_pil)
    td.polygon([
        (676, 704), (748, 688), (772, 742), (748, 804), (682, 788),
    ], fill=(138, 134, 122, 255))
    td.polygon([
        (684, 736), (754, 728), (764, 788), (702, 796),
    ], fill=(108, 105, 96, 255))
    td.polygon([
        (686, 698), (766, 684), (772, 708), (692, 718),
    ], fill=(182, 178, 162, 255))
    tail_back = add_gouache_grain(np.array(tail_back_pil, dtype=np.uint8), seed=149, strength=3.4)
    tail_back[..., 3] = np.clip(cv2.GaussianBlur(tail_back[..., 3].astype(np.float32), (0, 0), 1.0), 0, 255).astype(np.uint8)
    tail_im = alpha_over(tail_back, tail_cut)
    parts_saved['tail'] = tail_im
    save_cropped('tail', tail_im, meta, pad=8)

    # =========================================================================
    # 8. LEGS (`leg_l`, `leg_r`) & TARNISHED BRASS LUGGAGE TAG (`tag_1`, child of `leg_r`)
    # =========================================================================
    # Front/Left webbed leg (`leg_l`, pivot LEG_L_HIP=(564, 834) — pure orange leg, zero belly fluff!)
    m_leg_l = poly_mask((H, W), [
        (548, 836), (590, 836), (598, 872), (576, 932), (598, 1016),
        (572, 1054), (528, 1054), (498, 988), (496, 916), (526, 868),
    ])
    # Exclude pale belly plumage pixels near top of thigh (y < 846 where bright grey/ivory r-b < 24)
    m_leg_l[(yy < 848) & ((r_f - b_f) < 22.0)] = 0
    leg_l_cut = feather_cut(src, m_leg_l, feather_px=0.6)
    # Paint clean tapered orange-ochre thigh stem extending behind belly (y = 796..848)
    ll_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lld = ImageDraw.Draw(ll_back_pil)
    lld.polygon([(548, 796), (574, 796), (586, 850), (558, 850)], fill=(96, 68, 40, 255))
    lld.polygon([(551, 798), (571, 798), (582, 848), (561, 848)], fill=(138, 96, 54, 255))
    lld.polygon([(554, 800), (564, 800), (574, 846), (564, 846)], fill=(160, 114, 64, 255))
    ll_back = add_gouache_grain(np.array(ll_back_pil, dtype=np.uint8), seed=151, strength=2.6)
    ll_back[..., 3] = np.clip(cv2.GaussianBlur(ll_back[..., 3].astype(np.float32), (0, 0), 0.9), 0, 255).astype(np.uint8)
    leg_l_im = alpha_over(ll_back, leg_l_cut)
    parts_saved['leg_l'] = leg_l_im
    save_cropped('leg_l', leg_l_im, meta, pad=8)

    # Rear/Right webbed leg (`leg_r`, pivot LEG_R_HIP=(648, 822), keeps brass ankle ring!)
    m_leg_r = poly_mask((H, W), [
        (630, 822), (674, 822), (692, 874), (674, 914), (672, 938),
        (696, 998), (710, 1054), (668, 1094), (620, 1094), (596, 1044),
        (602, 974), (622, 916), (624, 862),
    ])
    m_leg_r[(yy < 836) & ((r_f - b_f) < 22.0)] = 0
    # Cleanly remove the wire loop & brass luggage tag hanging to the right of (669, 920)
    m_tag_excl = poly_mask((H, W), [
        (668, 916), (758, 912), (762, 1004), (676, 1004), (670, 948),
    ])
    m_leg_r[m_tag_excl > 0] = 0
    leg_r_cut = feather_cut(src, m_leg_r, feather_px=0.6)
    # Paint clean tapered upper thigh stem behind belly (y = 786..838) + crisp intact right rim of brass ankle ring
    lr_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lrd = ImageDraw.Draw(lr_back_pil)
    lrd.polygon([(630, 788), (660, 788), (678, 840), (642, 840)], fill=(96, 68, 40, 255))
    lrd.polygon([(634, 790), (656, 790), (674, 838), (646, 838)], fill=(138, 96, 54, 255))
    lrd.polygon([(638, 792), (650, 792), (666, 836), (652, 836)], fill=(162, 114, 64, 255))
    # Tiny rounded brass ring cap at (664..671, 914..930) so ring looks unbroken behind swinging wire loop
    lrd.ellipse([656, 912, 672, 932], fill=(104, 92, 52, 255))
    lrd.ellipse([658, 915, 669, 928], fill=(142, 126, 72, 255))
    lr_back = add_gouache_grain(np.array(lr_back_pil, dtype=np.uint8), seed=157, strength=2.6)
    lr_back[..., 3] = np.clip(cv2.GaussianBlur(lr_back[..., 3].astype(np.float32), (0, 0), 0.9), 0, 255).astype(np.uint8)
    leg_r_im = alpha_over(lr_back, leg_r_cut)
    parts_saved['leg_r'] = leg_r_im
    save_cropped('leg_r', leg_r_im, meta, pad=8)

    # Tarnished Brass Luggage Tag (`tag_1`, pivot TAG_PIVOT=(666, 924), child of `leg_r`!)
    m_tag = poly_mask((H, W), [
        (660, 914), (712, 916), (756, 950), (754, 996), (718, 1000),
        (676, 962), (662, 938),
    ])
    # Exclude ankle orange skin / brass band left of x=667 except the wire link
    m_tag[(xx < 667) & ((yy < 918) | (yy > 934))] = 0
    tag_cut = feather_cut(src, m_tag, feather_px=0.55)
    # Paint intact dark-brass wire link loop right around pivot (666, 924) -> (688, 938) so it stays hooked!
    tag_ring_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    trd = ImageDraw.Draw(tag_ring_pil)
    trd.line([(664, 922), (688, 936)], fill=(68, 60, 34, 255), width=6)
    trd.line([(665, 922), (688, 935)], fill=(148, 132, 78, 255), width=3)
    trd.ellipse([660, 918, 672, 930], outline=(76, 66, 38, 255), width=3)
    trd.ellipse([661, 919, 671, 929], outline=(156, 138, 82, 255), width=1)
    tag_ring = np.array(tag_ring_pil, dtype=np.uint8)
    tag_im = alpha_over(tag_ring, tag_cut)
    parts_saved['tag_1'] = tag_im
    save_cropped('tag_1', tag_im, meta, pad=8)

    # =========================================================================
    # 9. TORSO (`torso`, pivot BODY_CENTER=(530, 680) — plump soot-smudged body + FULL BACK PLUMAGE!)
    # =========================================================================
    m_torso = poly_mask((H, W), [
        (338, 560), (470, 540), (512, 578), (558, 606), (632, 636),
        (694, 654), (748, 694), (754, 756), (714, 804), (668, 834),
        (606, 842), (528, 836), (434, 808), (356, 754), (314, 674),
        (310, 600),
    ])
    # Exclude dark slate-grey near-wing trailing feathers overlapping the back/flank
    m_wing_slate_excl = poly_mask((H, W), [
        (510, 535), (710, 535), (710, 660), (642, 654), (586, 624),
        (540, 610), (506, 594),
    ])
    # Only erase pixels that are actually slate-grey wing (b_f > r_f - 2 and r_f < 145) OR inside the upper wing zone
    is_near_wing_px = (
        (m_wing_slate_excl > 0)
        & ((yy < 622) | (((b_f - r_f) >= -3.0) & (r_f < 138.0)))
    )
    m_torso[is_near_wing_px] = 0
    torso_cut = feather_cut(src, m_torso, feather_px=0.80)

    # Paint FULL continuous dusty-ivory & soot-dusted back/shoulder plumage BEHIND `wing_near_in` & `neck`!
    # This guarantees ZERO seam gap even when `wing_near_in` swings -70 deg down or +30 deg up!
    torso_back_pil = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tbd = ImageDraw.Draw(torso_back_pil)
    # Main plump back & shoulder silhouette curving cleanly from nape (458, 520) -> back (605, 576) -> rump (736, 690)
    tbd.polygon([
        (366, 558), (424, 514), (496, 516), (578, 554), (654, 604),
        (718, 654), (748, 704), (720, 774), (630, 810), (492, 796),
        (370, 728), (344, 636),
    ], fill=(182, 174, 156, 255))
    # Lit upper-back dusty-ivory feather highlight plane (matches bright gull neck/chest)
    tbd.polygon([
        (418, 524), (496, 522), (572, 558), (642, 606), (696, 652),
        (648, 668), (558, 632), (470, 608), (404, 578),
    ], fill=(196, 188, 170, 255))
    # Soft warm-grey mid-flank shadow plane under the wing root
    tbd.polygon([
        (518, 586), (622, 616), (714, 666), (736, 718), (682, 756),
        (580, 738), (506, 666),
    ], fill=(154, 148, 134, 255))
    # Subtle soot-smudge tufts along upper back & rump matching gull's chimney-ash character!
    tbd.polygon([
        (606, 636), (674, 658), (722, 700), (686, 734), (618, 706),
    ], fill=(116, 113, 104, 255))
    # Soft dark contour rim along upper back edge (matching Mega Crit irregular thin dark local contour)
    tbd.line(
        [(434, 516), (498, 518), (578, 555), (654, 605), (716, 655), (746, 698)],
        fill=(84, 82, 74, 255),
        width=5,
    )
    # A few tiny soot speckles along the painted lower-back transition
    rng_sp = np.random.default_rng(509)
    for _ in range(28):
        sx = rng_sp.uniform(520.0, 690.0)
        sy = rng_sp.uniform(615.0, 715.0)
        rs = rng_sp.uniform(1.3, 2.8)
        tbd.ellipse([sx - rs, sy - rs, sx + rs, sy + rs], fill=(56, 56, 52, 165))

    torso_back = add_gouache_grain(np.array(torso_back_pil, dtype=np.uint8), seed=163, strength=3.8)
    torso_back[..., 3] = np.clip(cv2.GaussianBlur(torso_back[..., 3].astype(np.float32), (0, 0), 1.2), 0, 255).astype(np.uint8)
    torso_im = alpha_over(torso_back, torso_cut)
    parts_saved['torso'] = torso_im
    save_cropped('torso', torso_im, meta, pad=8)

    # =========================================================================
    # 10. REFINED MEGA CRIT GOUACHE VFX (`HIDDEN_AT_REST`)
    # =========================================================================
    soot1_im = make_soot_puff(W, H, SOOT_1_POS[0], SOOT_1_POS[1], variant=0)
    soot2_im = make_soot_puff(W, H, SOOT_2_POS[0], SOOT_2_POS[1], variant=1)
    f1_im = make_gull_feather(W, H, FEATHER_1_POS[0], FEATHER_1_POS[1], variant=0)
    f2_im = make_gull_feather(W, H, FEATHER_2_POS[0], FEATHER_2_POS[1], variant=1)
    f3_im = make_gull_feather(W, H, FEATHER_3_POS[0], FEATHER_3_POS[1], variant=2)
    smear_im = make_swoop_smear(W, H)

    parts_saved['soot_puff_1'] = soot1_im
    parts_saved['soot_puff_2'] = soot2_im
    parts_saved['feather_1'] = f1_im
    parts_saved['feather_2'] = f2_im
    parts_saved['feather_3'] = f3_im
    parts_saved['swoop_smear'] = smear_im

    save_cropped('soot_puff_1', soot1_im, meta, pad=8)
    save_cropped('soot_puff_2', soot2_im, meta, pad=8)
    save_cropped('feather_1', f1_im, meta, pad=6)
    save_cropped('feather_2', f2_im, meta, pad=6)
    save_cropped('feather_3', f3_im, meta, pad=6)
    save_cropped('swoop_smear', smear_im, meta, pad=8)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Saved {len(meta)} surgical parts -> {PARTS}')

    # =========================================================================
    # 11. COMPREHENSIVE 8-TILE SEAM, WRIST-FOLD, JAW-CLAMP & VFX AUDIT PREVIEW!
    # =========================================================================
    tw, th = 460, 460
    sheet = Image.new('RGB', (tw * 4, th * 2), (22, 26, 36))

    def paste_tile(im_rgba: Image.Image, col: int, row: int, title: str, box=None) -> None:
        sub = im_rgba.crop(box) if box else im_rgba
        scale = min((tw - 16) / sub.width, (th - 36) / sub.height)
        nw, nh = max(1, int(round(sub.width * scale))), max(1, int(round(sub.height * scale)))
        res = sub.resize((nw, nh), Image.LANCZOS)
        tile = Image.new('RGBA', (tw, th), (26, 30, 42, 255))
        tile.alpha_composite(res, ((tw - nw) // 2, 30 + (th - 34 - nh) // 2))
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, tw, 26], fill=(16, 18, 26, 255))
        d.text((10, 6), title, fill=(248, 226, 152, 255))
        sheet.paste(tile.convert('RGB'), (col * tw, row * th))

    # Tile 1: Full Rest Reconstruction vs Master!
    order_vis = [
        'wing_far_out', 'wing_far_in', 'tail', 'leg_l', 'leg_r', 'tag_1',
        'torso', 'neck', 'jaw_lower', 'head', 'wing_near_out', 'wing_near_in',
    ]
    recon = Image.new('RGBA', (W, H), (26, 30, 42, 255))
    for pname in order_vis:
        recon.alpha_composite(Image.fromarray(parts_saved[pname], 'RGBA'))
    paste_tile(recon, 0, 0, '1. Full Rest Reconstruction (Zero-Crack Check)', box=(120, 90, 1090, 1120))

    # Tile 2: Exploded Parts Separation Audit
    expl = Image.new('RGBA', (W, H), (26, 30, 42, 255))
    offsets = {
        'wing_far_out': (-65, -75),
        'wing_far_in': (-35, -35),
        'tail': (+85, +15),
        'leg_l': (-25, +45),
        'leg_r': (+15, +45),
        'tag_1': (+65, +55),
        'torso': (0, 0),
        'neck': (-25, -20),
        'jaw_lower': (-55, +20),
        'head': (-55, -45),
        'wing_near_out': (+90, -75),
        'wing_near_in': (+45, -25),
    }
    for pname in order_vis:
        ox_p, oy_p = offsets[pname]
        tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        tmp.paste(Image.fromarray(parts_saved[pname], 'RGBA'), (ox_p, oy_p))
        expl.alpha_composite(tmp)
    paste_tile(expl, 1, 0, '2. Exploded 12-Part Dissection Audit', box=(80, 40, 1180, 1160))

    # Tile 3: Jaw Articulation Audit (Clamped Shut w/ Mock Card on `beak_card` vs Wide Open +26 deg!)
    # Note: PIL rotate(+deg) is CCW in Y-down screen space!
    # Wait: in PIL Y-down image coords, PIL.Image.rotate(+angle) rotates COUNTER-CLOCKWISE visually on screen!
    # A left-pointing vector (-1, 0) rotated visually CLOCKWISE (UP!) = PIL.rotate(-angle)!
    # A left-pointing vector (-1, 0) rotated visually COUNTER-CLOCKWISE (DOWN!) = PIL.rotate(+angle)!
    jaw_panel = Image.new('RGBA', (820, 420), (26, 30, 42, 255))
    for idx_j, (deg_spine, lbl, draw_card) in enumerate([(-15.5, 'CLAMPED (-15.5°)', True), (+24.0, 'WIDE OPEN (+24°)', False)]):
        sub_j = Image.new('RGBA', (W, H), (26, 30, 42, 255))
        sub_j.alpha_composite(Image.fromarray(parts_saved['neck'], 'RGBA'))
        # Spine rotation `deg_spine` is CCW in Y-up == CCW visually == PIL.rotate(+deg_spine)!
        # Double-check: vector (-144, +52) in screen Y-down; rotate CW visually (UP) by 15.5 deg -> PIL.rotate(-15.5)!
        # Wait: let's verify PIL's sign: PIL rotate(+theta) rotates an image CCW visually -> (-1, 0) goes to (-cos, +sin) = DOWN!
        # So Spine +theta (CCW in Y-up) == PIL +theta (CCW visually)! Both send (-1, 0) DOWN!
        j_rot = Image.fromarray(parts_saved['jaw_lower'], 'RGBA').rotate(
            deg_spine, resample=Image.BICUBIC, center=JAW_PIVOT
        )
        sub_j.alpha_composite(j_rot)
        if draw_card:
            # Draw mock STS2 stolen card right at BEAK_CARD_POS (236, 512) sandwiched between jaw_lower & head!
            cd = ImageDraw.Draw(sub_j)
            bx, by = BEAK_CARD_POS
            card_pts = [(bx - 48, by - 14), (bx + 26, by - 6), (bx + 18, by + 92), (bx - 56, by + 84)]
            cd.polygon(card_pts, fill=(44, 52, 74, 235), outline=(232, 198, 118, 255))
            cd.ellipse([bx - 5, by - 5, bx + 5, by + 5], fill=(255, 72, 72, 255))
        sub_j.alpha_composite(Image.fromarray(parts_saved['head'], 'RGBA'))
        cr = sub_j.crop((145, 340, 505, 650)).resize((390, 336), Image.LANCZOS)
        jaw_panel.paste(cr, (12 + idx_j * 404, 58))
        jd_p = ImageDraw.Draw(jaw_panel)
        jd_p.text((90 + idx_j * 404, 24), lbl, fill=(176, 242, 198, 255))
    paste_tile(jaw_panel, 2, 0, '3. Jaw Clamp + beak_card vs Wide-Open Audit')

    # Tile 4: Near Wing Wrist Bend Seam Audit (-46 deg Folded Upstroke vs +16 deg Whipped Downstroke!)
    wn_panel = Image.new('RGBA', (840, 440), (26, 30, 42, 255))
    for idx_w, (deg_w, lbl) in enumerate([(-46.0, 'Wrist FOLD (-46°)'), (+16.0, 'Wrist EXTEND (+16°)')]):
        sub_w = Image.new('RGBA', (W, H), (26, 30, 42, 255))
        wo_rot = Image.fromarray(parts_saved['wing_near_out'], 'RGBA').rotate(
            deg_w, resample=Image.BICUBIC, center=WING_NEAR_WR
        )
        sub_w.alpha_composite(wo_rot)
        sub_w.alpha_composite(Image.fromarray(parts_saved['wing_near_in'], 'RGBA'))
        cr = sub_w.crop((470, 90, 1120, 740)).resize((395, 395), Image.LANCZOS)
        wn_panel.paste(cr, (12 + idx_w * 414, 34))
        wd_p = ImageDraw.Draw(wn_panel)
        wd_p.text((100 + idx_w * 414, 10), lbl, fill=(176, 242, 198, 255))
    paste_tile(wn_panel, 3, 0, '4. Near Wing Wrist Bend (-46° / +16° Zero-Crack)')

    # Tile 5: Torso Back Plumage Backing Audit (Near Wing Removed!)
    torso_prev = Image.new('RGBA', (W, H), (26, 30, 42, 255))
    torso_prev.alpha_composite(Image.fromarray(parts_saved['tail'], 'RGBA'))
    torso_prev.alpha_composite(Image.fromarray(parts_saved['leg_l'], 'RGBA'))
    torso_prev.alpha_composite(Image.fromarray(parts_saved['leg_r'], 'RGBA'))
    torso_prev.alpha_composite(Image.fromarray(parts_saved['torso'], 'RGBA'))
    torso_prev.alpha_composite(Image.fromarray(parts_saved['neck'], 'RGBA'))
    paste_tile(torso_prev, 0, 1, '5. Torso Back Plumage Backing (Wing Removed)', box=(280, 460, 880, 960))

    # Tile 6: Far Wing Wrist Bend Seam Audit (-38 deg Fold vs +24 deg Spread)
    wf_panel = Image.new('RGBA', (820, 440), (26, 30, 42, 255))
    for idx_w, (deg_w, lbl) in enumerate([(-38.0, 'Far Wrist -38°'), (+24.0, 'Far Wrist +24°')]):
        sub_f = Image.new('RGBA', (W, H), (26, 30, 42, 255))
        fo_rot = Image.fromarray(parts_saved['wing_far_out'], 'RGBA').rotate(
            deg_w, resample=Image.BICUBIC, center=WING_FAR_WR
        )
        sub_f.alpha_composite(fo_rot)
        sub_f.alpha_composite(Image.fromarray(parts_saved['wing_far_in'], 'RGBA'))
        cr = sub_f.crop((280, 80, 680, 560)).resize((345, 414), Image.LANCZOS)
        wf_panel.paste(cr, (32 + idx_w * 400, 22))
        fd_p = ImageDraw.Draw(wf_panel)
        fd_p.text((110 + idx_w * 400, 6), lbl, fill=(176, 242, 198, 255))
    paste_tile(wf_panel, 1, 1, '6. Far Wing Wrist Bend (-38° / +24° Zero-Crack)')

    # Tile 7: Legs + Brass Ankle Band + Swinging Tag Audit (-40 deg & +45 deg)
    leg_prev = Image.new('RGBA', (W, H), (26, 30, 42, 255))
    leg_prev.alpha_composite(Image.fromarray(parts_saved['leg_l'], 'RGBA'))
    leg_prev.alpha_composite(Image.fromarray(parts_saved['leg_r'], 'RGBA'))
    for td_a in (-40.0, 0.0, +45.0):
        t_rot = Image.fromarray(parts_saved['tag_1'], 'RGBA').rotate(
            td_a, resample=Image.BICUBIC, center=TAG_PIVOT
        )
        leg_prev.alpha_composite(t_rot)
    paste_tile(leg_prev, 2, 1, '7. Webbed Legs + Brass Tag Hinge (-40/0/+45°)', box=(470, 770, 790, 1110))

    # Tile 8: All Refined Mega Crit Gouache VFX (Soot Puffs + 3 Feathers + Additive Swoop Smear)
    vfx_prev = Image.new('RGBA', (W, H), (24, 28, 38, 255))
    # Place soot puffs at 0.54 alpha (matching real animation alpha cap!)
    for s_arr, shift in ((soot1_im, (40, -140)), (soot2_im, (240, -110))):
        sa = s_arr.copy()
        sa[..., 3] = np.clip(sa[..., 3].astype(np.float32) * 0.54, 0, 255).astype(np.uint8)
        tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        tmp.paste(Image.fromarray(sa, 'RGBA'), shift)
        vfx_prev.alpha_composite(tmp)
    # Place 3 gull feathers cleanly separated
    for f_arr, shift in ((f1_im, (-90, 80)), (f2_im, (40, 80)), (f3_im, (175, 50))):
        tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        tmp.paste(Image.fromarray(f_arr, 'RGBA'), shift)
        vfx_prev.alpha_composite(tmp)
    # Composite additive swoop smear at 0.58 alpha
    sm_a = smear_im.copy()
    sm_a[..., 3] = np.clip(sm_a[..., 3].astype(np.float32) * 0.58, 0, 255).astype(np.uint8)
    tmp_sm = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tmp_sm.paste(Image.fromarray(sm_a, 'RGBA'), (120, -10))
    v_np = np.array(vfx_prev, dtype=np.float32)
    s_np = np.array(tmp_sm, dtype=np.float32)
    aa = s_np[..., 3:4] / 255.0
    v_np[..., :3] = np.clip(v_np[..., :3] + s_np[..., :3] * aa, 0, 255)
    vfx_prev = Image.fromarray(v_np.astype(np.uint8), 'RGBA')
    paste_tile(vfx_prev, 3, 1, '8. Refined VFX (Soot<=0.56 + 3 Feathers + Smear)', box=(160, 280, 740, 760))

    sheet.save(PREVIEW_LOCAL)
    print(f'Saved 8-tile parts & seam audit preview -> {PREVIEW_LOCAL}')


if __name__ == '__main__':
    main()
