"""V8 Surgical Part Extraction + Zero-Crack Mechanical Ball-Joints + Refined Atmospheric VFX
for ThingsBrakeFiend V2 (司闸鬼).

V8 Architectural Upgrades (eliminating every cutout / paper-doll artifact at the root):
1. ZERO-CRACK MECHANICAL ELBOW BALL-JOINTS & INDEPENDENT BRASS PAULDRONS:
   - `pauldron_l` & `pauldron_r` split cleanly off `torso` onto independent child bones, with clean
     weathered dark-iron shoulder backing painted behind them on `torso`!
   - `arm_r_el` placed on exact geometric elbow bend center `(914, 440)`. Jagged upper horn wing trimmed
     off `arm_r_forearm` into a clean rounded beveled iron elbow-cop cap centered on `(914, 440)`, riding
     over a seamless circular forged dark-iron elbow drum (`r=39px`) centered on `(914, 440)` on `arm_r_upper`
     -> ZERO V-notch and ZERO crack across `-70 deg .. +70 deg`!
   - `arm_l_el` placed at `(380, 538)` inside flared gauntlet cuff with matching rounded dusty-plum elbow
     ball cap on `arm_l_upper` and dark-iron cuff interior backing on `arm_l_forearm`!
2. 6 CRISP RIGID ARMORED IRON LEG SEGMENTS (`thigh_l/shin_l/boot_l`, `thigh_r/shin_r/boot_r`):
   - Split cleanly along the master art's painted mechanical knee creases & boot cuff rims (`100%` rigid per bone!).
   - Rounded dark-iron mechanical knee balls centered EXACTLY on `shin_l=(526, 818)` & `shin_r=(776, 832)`
     and dark-iron ankle plugs centered on `ankle_l=(534, 932)` & `ankle_r=(818, 934)` -> ZERO rubber spaghetti knees!
3. 2.5D MULTI-LAYER TORSO, BOILER DIAL PARALLAX, INDEPENDENT TWIN PIPES & 3-PANEL FLOWING COAT:
   - `dial_housing` (circular brass bezel + spotless needle-erased cream dial face) split cleanly onto `dial_mount`
     with weathered dark-iron boiler chest plate painted seamlessly behind it on `torso`!
   - `pipe_l` & `pipe_r` split into 2 independent curved tarnished-brass exhaust pipes with extended hidden stems!
   - Tattered plum coat split into 3 independent cloth panels (`coat_back`, `coat_l`, `coat_r`) with ZERO
     harsh horizontal backing strip over the thighs!
4. REFINED ATMOSPHERIC VFX (ZERO giant styrofoam boulders / neon banana / comic sun!):
   - 4 small, delicate, soft-feathered warm-ivory translucent curling steam wisps (`steam_l1/l2`, `steam_r1/r2`),
     ~45-50% smaller than V7 boulders, Gaussian-feathered to melt smoothly into the dark locomotive cab!
   - Sleek slender brushed-steel & pale-amber wheel motion smear (`wheel_smear`) with fine trailing spark needles!
   - 2-layer staggered ratchet sparks (`brake_spark_core` compact hot tooth flash + `brake_spark_spray` slender
     ballistic spark needles & ember streaks)!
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

SRC = ROOT / 'source_assets' / 'monsters' / 'brake_fiend' / 'brake_fiend_master.png'
PREVIEW_LOCAL = HERE / 'scratch' / 'brake_fiend_parts_preview.png'
PREVIEW_LOCAL.parent.mkdir(parents=True, exist_ok=True)

# Exact V8 measured landmarks in 1137x1142 master canvas (shared with rigdef.py & anims.py!)
DIAL_HUB = (602.0, 528.0)
ALARM_CENTER = (498.0, 162.0)
EYE_L_CENTER = (454.0, 307.0)
EYE_R_CENTER = (506.0, 299.0)
LEVER_PIVOT = (276.0, 970.0)
LEVER_GRIP = (208.0, 564.0)
WHEEL_HUB = (905.5, 697.0)
WHEEL_PERSP_SX = 0.979

ARM_L_EL = (380.0, 538.0)
ARM_R_EL = (914.0, 440.0)
KNEE_L = (526.0, 818.0)
ANKLE_L = (534.0, 932.0)
KNEE_R = (776.0, 832.0)
ANKLE_R = (818.0, 934.0)
PIPE_L_VENT = (658.0, 192.0)
PIPE_R_VENT = (752.0, 186.0)
SPARK_ORIGIN = (296.0, 886.0)
SMEAR_ANCHOR = (430.0, 580.0)
TETHER_PIVOT = (440.0, 620.0)
TETHER_LEN = 112.0
WHEEL_SPARK_PIVOT = (430.0, 580.0)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]]) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.fillPoly(m, [np.array(pts, dtype=np.int32)], 255)
    return m


def circle_mask(shape: tuple[int, int], cx: float, cy: float, r: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.circle(m, (int(round(cx)), int(round(cy))), int(round(r)), 255, -1)
    return m


def ellipse_mask(shape: tuple[int, int], cx: float, cy: float, rx: float, ry: float) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    cv2.ellipse(m, (int(round(cx)), int(round(cy))), (int(round(rx)), int(round(ry))), 0, 0, 360, 255, -1)
    return m


def feather_cut(src_rgba: np.ndarray, mask_u8: np.ndarray, feather_px: float = 0.75) -> np.ndarray:
    out = src_rgba.copy()
    if feather_px > 0:
        mf = cv2.GaussianBlur(mask_u8.astype(np.float32) / 255.0, (0, 0), feather_px)
    else:
        mf = mask_u8.astype(np.float32) / 255.0
    out[..., 3] = np.clip(out[..., 3].astype(np.float32) * mf, 0, 255).astype(np.uint8)
    return out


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
    print(f'  part {name:18s}: box=({x0:4d},{y0:4d}) size={x1-x0:4d}x{y1-y0:4d}')


def inpaint_dial_blank(src_rgba: np.ndarray) -> np.ndarray:
    """Cleanly erase the baked crimson speedometer needle + counterweight tail + hub inside the cream chest dial
    via 2D quadratic enamel lighting fit while strictly preserving all ticks and the crimson redline arc."""
    out = src_rgba.copy()
    H, W = out.shape[:2]
    cx, cy = DIAL_HUB
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)

    m_needle_body = poly_mask((H, W), [
        (580, 544), (591, 560), (605, 546), (614, 539), (615, 526),
        (634, 494), (632, 487), (625, 488), (602, 517), (590, 521),
        (588, 533),
    ])
    m_needle_body = cv2.dilate(m_needle_body, np.ones((5, 5), np.uint8))

    dx = (xx - cx) / 64.0
    dy = (yy - cy) / 72.0
    ell = dx * dx + dy * dy
    r_ch = out[..., 0].astype(np.float32)
    g_ch = out[..., 1].astype(np.float32)
    b_ch = out[..., 2].astype(np.float32)
    rad_arc = np.hypot(xx - 603.0, yy - 526.0)
    is_red_arc = (rad_arc > 51.5) & (xx > 626.0) & (r_ch > 118.0) & (g_ch < 82.0) & (b_ch < 80.0)
    m_needle_body[is_red_arc] = 0
    clean_cream = (
        (ell < 0.72)
        & (m_needle_body == 0)
        & (r_ch > 195.0)
        & (g_ch > 180.0)
        & (b_ch > 130.0)
        & ((r_ch - b_ch) < 88.0)
    )
    cy_s, cx_s = np.where(clean_cream)
    X_fit = np.stack([
        np.ones_like(cx_s, dtype=np.float64),
        (cx_s - cx) / 64.0,
        (cy_s - cy) / 72.0,
        ((cx_s - cx) / 64.0) ** 2,
        ((cx_s - cx) / 64.0) * ((cy_s - cy) / 72.0),
        ((cy_s - cy) / 72.0) ** 2,
    ], axis=1)

    mf = cv2.GaussianBlur(m_needle_body.astype(np.float32) / 255.0, (0, 0), 1.4)
    ny_f, nx_f = np.where(mf > 0.02)
    X_all = np.stack([
        np.ones_like(nx_f, dtype=np.float64),
        (nx_f - cx) / 64.0,
        (ny_f - cy) / 72.0,
        ((nx_f - cx) / 64.0) ** 2,
        ((nx_f - cx) / 64.0) * ((ny_f - cy) / 72.0),
        ((ny_f - cy) / 72.0) ** 2,
    ], axis=1)
    rng = np.random.default_rng(114)
    grain = rng.normal(0.0, 1.0, size=len(nx_f))

    pred_cream = np.zeros((len(nx_f), 3), dtype=np.float64)
    for ch in range(3):
        coef, *_ = np.linalg.lstsq(X_fit, out[cy_s, cx_s, ch].astype(np.float64), rcond=None)
        pred_cream[:, ch] = np.clip(X_all @ coef + grain, 0, 255)

    w = mf[ny_f, nx_f][:, None]
    orig_rgb = out[ny_f, nx_f, :3].astype(np.float64)
    blended = orig_rgb * (1.0 - w) + pred_cream * w
    out[ny_f, nx_f, :3] = np.clip(np.round(blended), 0, 255).astype(np.uint8)
    return out


def make_gauge_needle(W: int, H: int) -> np.ndarray:
    """Flat-painted Mega Crit lineless crimson speedometer needle + counterweight tail + brass hub
    centered at DIAL_HUB (602, 528), pointing straight UP (12 o'clock = 0 deg)."""
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy = DIAL_HUB

    sh_pts = [
        (cx + 2.0, cy - 51.0), (cx + 6.5, cy - 8.0), (cx + 10.5, cy + 1.0),
        (cx + 7.5, cy + 11.0), (cx + 9.5, cy + 24.0), (cx - 5.5, cy + 24.0),
        (cx - 4.0, cy + 11.0), (cx - 7.0, cy + 1.0), (cx - 3.5, cy - 8.0),
    ]
    d.polygon(sh_pts, fill=(92, 82, 62, 72))

    body_pts = [
        (cx, cy - 52.0), (cx + 5.2, cy - 8.5), (cx + 9.6, cy),
        (cx + 8.8, cy + 7.5), (cx + 5.0, cy + 12.0), (cx + 8.2, cy + 23.0),
        (cx - 8.2, cy + 23.0), (cx - 5.0, cy + 12.0), (cx - 8.8, cy + 7.5),
        (cx - 9.6, cy), (cx - 5.2, cy - 8.5),
    ]
    d.polygon(body_pts, fill=(144, 46, 40, 255))

    hi_pts = [
        (cx - 0.5, cy - 50.0), (cx + 0.6, cy - 6.0), (cx + 0.8, cy + 22.0),
        (cx - 7.4, cy + 22.0), (cx - 4.4, cy + 11.5), (cx - 8.0, cy + 6.5),
        (cx - 8.8, cy), (cx - 4.5, cy - 8.0),
    ]
    d.polygon(hi_pts, fill=(172, 62, 52, 255))

    lo_pts = [
        (cx + 0.6, cy - 46.0), (cx + 4.8, cy - 8.0), (cx + 9.0, cy),
        (cx + 8.2, cy + 7.2), (cx + 4.6, cy + 12.0), (cx + 7.6, cy + 22.5),
        (cx + 0.8, cy + 22.5),
    ]
    d.polygon(lo_pts, fill=(116, 36, 32, 255))

    d.ellipse([cx - 6.2, cy - 6.2, cx + 6.2, cy + 6.2], fill=(92, 74, 42, 255))
    d.ellipse([cx - 4.6, cy - 4.6, cx + 4.6, cy + 4.6], fill=(176, 152, 92, 255))
    d.polygon([
        (cx - 3.4, cy - 1.8), (cx + 1.4, cy - 3.6), (cx + 2.4, cy - 0.4), (cx - 2.4, cy + 1.2),
    ], fill=(224, 204, 146, 255))
    return np.array(im, dtype=np.uint8)


def make_ground_shadow(W: int, H: int) -> np.ndarray:
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    cx, cy, rx, ry = 540.0, 994.0, 375.0, 28.0
    d2 = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2
    a = np.exp(-2.15 * d2) * 140.0
    a = np.where(d2 < 1.9, a, 0.0)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = 18
    out[..., 1] = 16
    out[..., 2] = 22
    out[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return out


def make_alarm_glow(W: int, H: int) -> np.ndarray:
    """Painted warm-crimson beacon halo + crisp faceted starburst on helmet alarm dome (498, 162)."""
    cx, cy = ALARM_CENTER
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d_halo = ((xx - cx) / 68.0) ** 2 + ((yy - cy) / 58.0) ** 2
    halo = np.where(d_halo < 2.1, np.exp(-2.35 * d_halo) * 0.60, 0.0)
    d_core = ((xx - cx) / 26.0) ** 2 + ((yy - cy) / 26.0) ** 2
    core = np.where(d_core < 2.0, np.exp(-2.6 * d_core) * 0.90, 0.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(255.0 * np.minimum(1.0, halo * 1.15 + core * 1.0), 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * (halo * 0.16 + core * 0.42), 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * (halo * 0.10 + core * 0.24), 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(255.0 * np.minimum(1.0, halo * 0.85 + core), 0, 255).astype(np.uint8)

    star = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(star)
    sd.polygon([
        (cx - 58, cy + 2), (cx - 11, cy - 7), (cx, cy - 36), (cx + 11, cy - 7),
        (cx + 58, cy - 2), (cx + 11, cy + 7), (cx, cy + 31), (cx - 11, cy + 7),
    ], fill=(255, 118, 76, 150))
    sd.polygon([
        (cx - 34, cy + 1), (cx - 7, cy - 4), (cx, cy - 23), (cx + 7, cy - 4),
        (cx + 34, cy - 1), (cx + 7, cy + 4), (cx, cy + 19), (cx - 7, cy + 4),
    ], fill=(255, 224, 172, 220))
    base_im = Image.fromarray(out, 'RGBA')
    base_im.alpha_composite(star)
    return np.array(base_im, dtype=np.uint8)


def make_eyes_glow(W: int, H: int) -> np.ndarray:
    """Focused pale amber-lantern eye flare over Brake Fiend V2's uneven circular eyes."""
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    lx, ly = EYE_L_CENTER
    rx, ry = EYE_R_CENTER
    d.polygon([
        (lx - 15, ly), (lx - 10, ly - 13), (lx + 2, ly - 15), (lx + 14, ly - 8),
        (lx + 15, ly + 5), (lx + 7, ly + 15), (lx - 8, ly + 14),
    ], fill=(255, 222, 138, 165))
    d.polygon([
        (lx - 10, ly), (lx - 6, ly - 9), (lx + 2, ly - 10), (lx + 9, ly - 5),
        (lx + 10, ly + 4), (lx + 4, ly + 10), (lx - 6, ly + 9),
    ], fill=(255, 248, 212, 235))

    d.polygon([
        (rx - 24, ry + 1), (rx - 16, ry - 20), (rx + 4, ry - 24), (rx + 22, ry - 13),
        (rx + 24, ry + 8), (rx + 12, ry + 23), (rx - 12, ry + 22),
    ], fill=(255, 222, 138, 175))
    d.polygon([
        (rx - 16, ry + 1), (rx - 10, ry - 14), (rx + 3, ry - 16), (rx + 15, ry - 8),
        (rx + 16, ry + 6), (rx + 8, ry + 16), (rx - 9, ry + 15),
    ], fill=(255, 248, 214, 242))

    arr = np.array(im, dtype=np.float32)
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (0, 0), 2.0)
    return np.clip(arr, 0, 255).astype(np.uint8)


def make_delicate_steam_wisp(
    W: int,
    H: int,
    base_x: float,
    base_y: float,
    dx_dir: float,
    scale: float = 1.0,
    variant: int = 0,
) -> np.ndarray:
    """Delicate, small (~55-75px), soft-feathered warm-ivory curling locomotive steam wisp!
    ZERO opaque grey styrofoam rock edges! Built from layered translucent S-curve vapor tendrils
    and tiny dissolving mist puffs with smooth Gaussian edge feathering so it melts organically
    into the dark locomotive cab at slot alpha <= 0.56."""
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    s = scale
    sgn = 1.0 if dx_dir >= 0 else -1.0

    def pt(lx: float, ly: float) -> tuple[float, float]:
        return (base_x + sgn * lx * s, base_y + ly * s)

    # Distinct organic S-curl shapes across variants 0..3 so no two wisps ever look stamped!
    curl = [0.0, 7.0, -5.0, 9.0][variant % 4]
    tall = [0.0, -9.0, 5.0, -6.0][variant % 4]
    lean = [0.0, 6.0, -4.0, 10.0][variant % 4]

    # 1. Soft atmospheric outer warm-mist veil (very low-contrast pale parchment-grey, NEVER dark rock!)
    d.polygon([
        pt(-4, 2), pt(-9, -14), pt(-14 - curl * 0.3, -34), pt(-6, -54 + tall * 0.4),
        pt(6 + lean * 0.4, -76 + tall), pt(28 + lean, -88 + tall), pt(46 + lean, -76 + tall),
        pt(42 + lean * 0.8, -54 + tall * 0.5), pt(26 + curl * 0.5, -36),
        pt(16, -18), pt(6, 2),
    ], fill=(198, 192, 180, 108))

    # 2. Inner curling vapor ribbon (graceful tapered S-plume rising from brass pipe crest)
    d.polygon([
        pt(-2, 0), pt(-6, -15), pt(-8 - curl * 0.25, -34), pt(2, -52 + tall * 0.4),
        pt(14 + lean * 0.5, -68 + tall * 0.8), pt(30 + lean * 0.8, -74 + tall),
        pt(38 + lean * 0.8, -62 + tall * 0.8), pt(26 + lean * 0.5, -48 + tall * 0.4),
        pt(14 + curl * 0.3, -30), pt(9, -14), pt(3, 0),
    ], fill=(228, 222, 208, 152))

    # 3. Lit warm-ivory mist crown highlight wisps (airy, delicate, curling off the top!)
    d.polygon([
        pt(4, -42 + tall * 0.3), pt(14 + lean * 0.4, -64 + tall * 0.8),
        pt(28 + lean * 0.7, -72 + tall), pt(34 + lean * 0.7, -64 + tall * 0.8),
        pt(20 + lean * 0.3, -52 + tall * 0.4), pt(10, -38),
    ], fill=(246, 240, 228, 178))

    # 4. Two tiny detached trailing vapor curls dissolving upward-outward
    d.polygon([
        pt(40 + lean, -78 + tall), pt(54 + lean, -88 + tall),
        pt(62 + lean, -80 + tall), pt(50 + lean, -70 + tall),
    ], fill=(232, 226, 214, 118))
    d.polygon([
        pt(-16 - curl * 0.2, -46 + tall * 0.3), pt(-10, -60 + tall * 0.5),
        pt(-2, -54 + tall * 0.4), pt(-10, -42),
    ], fill=(222, 216, 204, 104))

    arr = np.array(im, dtype=np.float32)
    # Soft Gaussian feather on BOTH RGB and Alpha so the wisp melts naturally into dark cab lighting!
    arr[..., 3] = cv2.GaussianBlur(arr[..., 3], (0, 0), 3.4)
    for ch in range(3):
        arr[..., ch] = cv2.GaussianBlur(arr[..., ch], (0, 0), 2.2)

    # Subtle vertical & radial vapor dissipation gradient (denser near curl heart, whisper-soft at tail & top!)
    ys, xs = np.where(arr[..., 3] > 2.0)
    if len(xs) > 0:
        rng = np.random.default_rng(211 + variant * 31)
        y0, y1 = max(0, int(ys.min()) - 4), min(H, int(ys.max()) + 5)
        x0, x1 = max(0, int(xs.min()) - 4), min(W, int(xs.max()) + 5)
        h_s, w_s = y1 - y0, x1 - x0
        mist_n = rng.uniform(0.82, 1.12, size=(max(2, h_s // 5), max(2, w_s // 5))).astype(np.float32)
        mist_n = cv2.resize(mist_n, (w_s, h_s), interpolation=cv2.INTER_CUBIC)
        mist_n = cv2.GaussianBlur(mist_n, (0, 0), 2.0)
        arr[y0:y1, x0:x1, 3] = np.clip(arr[y0:y1, x0:x1, 3] * mist_n, 0.0, 215.0)
    return np.clip(arr, 0, 255).astype(np.uint8)


def make_wheel_smear(W: int, H: int) -> np.ndarray:
    """Sleek, refined, translucent brushed-steel & pale-amber curved kinetic motion smear + fine spark needles!
    Replaces V7's thick neon-orange belly banana. Leading outer apex anchored right at SMEAR_ANCHOR (430, 580)
    (curvature center at (576, 580), radius ~146px) so it sweeps cleanly OUT IN FRONT of the wheel & chain tip!"""
    cx, cy = 576.0, 580.0

    def ribbon_pts(n_pts: int, a0: float, a1: float, r_outer: float, thick: float, skew: float = 0.72):
        out_p, in_p = [], []
        for i in range(n_pts + 1):
            u = i / n_pts
            ang = math.radians(a0 + (a1 - a0) * u)
            ca, sa = math.cos(ang), math.sin(ang)
            # Razor-sharp tapered crescent profile: needle tips at both ends, slender body!
            env = (math.sin(u * math.pi) ** 1.15) * (0.18 + 0.82 * (u ** skew))
            th = max(1.0, thick * env)
            out_p.append((cx + r_outer * ca, cy + r_outer * sa))
            in_p.append((cx + (r_outer - th) * ca, cy + (r_outer - th) * sa))
        return out_p + in_p[::-1]

    # Layer 1: Soft translucent forged-steel motion-blur wake (blurred slightly for real kinetic smear!)
    wake_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wake_im)
    wd.polygon(ribbon_pts(20, 114.0, 248.0, 152.0, 36.0, skew=0.60), fill=(182, 194, 212, 152))
    wd.polygon(ribbon_pts(18, 122.0, 246.0, 149.0, 24.0, skew=0.68), fill=(244, 206, 134, 196))
    wake_arr = np.array(wake_im, dtype=np.float32)
    wake_arr[..., 3] = cv2.GaussianBlur(wake_arr[..., 3], (0, 0), 2.2)
    for ch in range(3):
        wake_arr[..., ch] = cv2.GaussianBlur(wake_arr[..., ch], (0, 0), 1.3)

    # Layer 2: Crisp slender metallic-amber & hot-ivory leading rim streak + ultra-fine spark needles!
    sharp_im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sharp_im)
    sd.polygon(ribbon_pts(18, 130.0, 246.0, 148.0, 14.5, skew=0.74), fill=(252, 222, 154, 236))
    sd.polygon(ribbon_pts(16, 144.0, 244.0, 147.0, 7.2, skew=0.80), fill=(255, 252, 234, 250))
    # Parallel hair-thin secondary steel wind-line trailing slightly inside the main arc
    sd.polygon(ribbon_pts(14, 126.0, 226.0, 124.0, 5.5, skew=0.58), fill=(224, 232, 244, 180))

    # Fine slender tangential metallic spark needles peeling off the spinning iron wheel rim!
    needles = [
        (140.0, 158.0, -5.0, 22.0, 2.0, (246, 206, 132, 205)),
        (164.0, 163.0, -3.0, 28.0, 2.3, (255, 244, 212, 232)),
        (188.0, 165.0, +2.0, 32.0, 2.4, (255, 236, 186, 236)),
        (210.0, 161.0, +4.0, 26.0, 2.1, (244, 194, 114, 212)),
        (230.0, 154.0, +5.0, 20.0, 1.9, (255, 240, 198, 216)),
        (174.0, 118.0, -6.0, 18.0, 1.7, (226, 206, 164, 178)),
        (202.0, 120.0, +3.0, 20.0, 1.8, (242, 212, 150, 186)),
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
            (sx - 0.65 * L * ca, sy - 0.65 * L * sa),
            (sx - 0.1 * L * ca - hw * nx, sy - 0.1 * L * sa - hw * ny),
        ], fill=col)

    out_pil = Image.fromarray(np.clip(wake_arr, 0, 255).astype(np.uint8), 'RGBA')
    out_pil.alpha_composite(sharp_im)
    return np.array(out_pil, dtype=np.uint8)


def make_brake_spark_core(W: int, H: int) -> np.ndarray:
    """Layer 1 of 2-layer ratchet spark: compact (~90x70px), hot ivory-gold metal-on-metal contact flash
    seated right at the iron quadrant teeth SPARK_ORIGIN (296, 886). Lives only ~4-5 frames!"""
    cx, cy = SPARK_ORIGIN
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d2 = ((xx - cx) / 38.0) ** 2 + ((yy - (cy - 10.0)) / 28.0) ** 2
    glow = np.where(d2 < 2.2, np.exp(-2.6 * d2) * 0.78, 0.0)

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[..., 0] = np.clip(255.0 * glow * 1.15, 0, 255).astype(np.uint8)
    out[..., 1] = np.clip(255.0 * glow * 0.80, 0, 255).astype(np.uint8)
    out[..., 2] = np.clip(255.0 * glow * 0.34, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(255.0 * glow, 0, 255).astype(np.uint8)

    glint = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glint)
    # Crisp asymmetric hot-gold metal-scrape flash
    gd.polygon([
        (cx - 46, cy + 2), (cx - 12, cy - 8), (cx - 28, cy - 34), (cx - 3, cy - 15),
        (cx + 16, cy - 42), (cx + 12, cy - 12), (cx + 50, cy - 18), (cx + 16, cy + 3),
        (cx - 8, cy + 7),
    ], fill=(255, 206, 98, 224))
    gd.polygon([
        (cx - 26, cy + 1), (cx - 7, cy - 5), (cx - 14, cy - 22), (cx, cy - 9),
        (cx + 10, cy - 26), (cx + 8, cy - 7), (cx + 30, cy - 10), (cx + 9, cy + 2),
    ], fill=(255, 250, 224, 248))

    base = Image.fromarray(out, 'RGBA')
    base.alpha_composite(glint)
    return np.array(base, dtype=np.uint8)


def make_brake_spark_spray(W: int, H: int) -> np.ndarray:
    """Layer 2 of 2-layer ratchet spark: crisp, slender ballistic spark needles & fine ember streaks
    shooting sharply forward-up & back-up off the notched quadrant teeth (ZERO chunky comic sun!)."""
    cx, cy = SPARK_ORIGIN
    im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    # Slender ballistic streaks (half-width only 1.8..3.4px!)
    streaks = [
        (-168.0, 24.0, 118.0, 2.2, (255, 192, 82, 224)),
        (-154.0, 32.0, 154.0, 2.8, (255, 238, 178, 244)),
        (-142.0, 18.0, 134.0, 2.4, (246, 146, 52, 230)),
        (-131.0, 48.0, 168.0, 2.3, (255, 224, 134, 234)),
        (-116.0, 28.0, 114.0, 2.0, (242, 126, 44, 218)),
        (-86.0,  34.0, 106.0, 1.9, (255, 210, 110, 214)),
        (-66.0,  26.0, 148.0, 2.6, (255, 236, 168, 240)),
        (-52.0,  38.0, 176.0, 3.0, (255, 246, 204, 248)),
        (-40.0,  22.0, 130.0, 2.3, (248, 152, 54, 232)),
        (-26.0,  32.0, 144.0, 2.5, (255, 216, 114, 234)),
        (-12.0,  24.0, 102.0, 2.0, (238, 114, 42, 216)),
    ]
    for ad, r0, r1, hw, col in streaks:
        ar = math.radians(ad)
        ca, sa = math.cos(ar), math.sin(ar)
        nx, ny = -sa, ca
        rm = r0 + 0.64 * (r1 - r0)
        d.polygon([
            (cx + r1 * ca, cy + r1 * sa),
            (cx + rm * ca + hw * nx, cy + rm * sa + hw * ny),
            (cx + r0 * ca, cy + r0 * sa),
            (cx + rm * ca - hw * nx, cy + rm * sa - hw * ny),
        ], fill=col)

    # Tiny hot-iron ember specks at outer ballistic arcs
    specks = [
        (-162.0, 136.0, 3.8, (255, 222, 126, 226)),
        (-146.0, 174.0, 4.2, (255, 248, 208, 238)),
        (-122.0, 146.0, 3.4, (248, 162, 62, 218)),
        (-74.0,  132.0, 3.2, (255, 224, 128, 222)),
        (-58.0,  194.0, 4.4, (255, 246, 198, 240)),
        (-34.0,  166.0, 3.8, (250, 174, 72, 226)),
        (-18.0,  124.0, 3.0, (244, 144, 52, 212)),
    ]
    for ad, rc, sz, col in specks:
        ar = math.radians(ad)
        px = cx + rc * math.cos(ar)
        py = cy + rc * math.sin(ar)
        ca, sa = math.cos(ar), math.sin(ar)
        nx, ny = -sa, ca
        d.polygon([
            (px + sz * 1.4 * ca, py + sz * 1.4 * sa),
            (px + sz * 0.55 * nx, py + sz * 0.55 * ny),
            (px - sz * 1.0 * ca, py - sz * 1.0 * sa),
            (px - sz * 0.55 * nx, py - sz * 0.55 * ny),
        ], fill=col)

    return np.array(im, dtype=np.uint8)


def unsquash_wheel_around_hub(wheel_rgba: np.ndarray, hub_x: float, sx: float) -> np.ndarray:
    """Horizontally expand `brake_wheel` around `hub_x` by `1 / sx` for true wobble-free 360 deg spin."""
    if abs(sx - 1.0) < 1e-4:
        return wheel_rgba
    H, W = wheel_rgba.shape[:2]
    inv_sx = 1.0 / sx
    M = np.array([
        [inv_sx, 0.0, hub_x * (1.0 - inv_sx)],
        [0.0, 1.0, 0.0],
    ], dtype=np.float32)
    W_pad = max(W, int(math.ceil(hub_x + (W - hub_x) * inv_sx)) + 16)
    return cv2.warpAffine(
        wheel_rgba, M, (W_pad, H),
        flags=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )


def _draw_iron_joint_ball(d: ImageDraw.ImageDraw, cx: float, cy: float, r: float, pin_r: float = 7.0) -> None:
    """Paint a clean forged dark-iron mechanical ball/drum joint centered EXACTLY on pivot `(cx, cy)`."""
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(38, 40, 44, 255))
    d.ellipse([cx - (r - 2.5), cy - (r - 2.5), cx + (r - 2.5), cy + (r - 2.5)], fill=(54, 56, 60, 255))
    d.ellipse([cx - (r - 6.0), cy - (r - 6.0), cx + (r - 9.0), cy + (r - 9.0)], fill=(70, 72, 76, 255))
    if pin_r > 0:
        d.ellipse([cx - pin_r, cy - pin_r, cx + pin_r, cy + pin_r], fill=(42, 44, 48, 255))
        d.ellipse([cx - pin_r * 0.55, cy - pin_r * 0.55, cx + pin_r * 0.55, cy + pin_r * 0.55], fill=(82, 84, 88, 255))


def make_seamless_brake_wheel(W: int, H: int) -> np.ndarray:
    """100% 60-deg rotationally symmetric, authentic Mega Crit flat-faceted gouache cast-iron 6-spoke brake wheel
    centered EXACTLY on `WHEEL_HUB = (905.5, 697.0)`, outer radius ~93px.
    Matches the master art's exact olive-weathered cast-iron palette & tarnished brass hub collar with ZERO
    clone-stamp seams at rest OR spinning -1080 deg in mid-air!"""
    whx, why = WHEEL_HUB
    # Local 4x supersampled patch centered at (120.5, 120.0) placed at (785, 577) -> exact subpixel WHEEL_HUB!
    px0, py0 = 785, 577
    pw, ph = 242, 242
    S = 4
    lcx = (whx - px0) * S
    lcy = (why - py0) * S

    im_hi = Image.new('RGBA', (pw * S, ph * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im_hi)

    # Exact master-sampled cast-iron & tarnished-brass gouache palette
    INK = (42, 46, 38, 255)
    DEEP = (58, 60, 50, 255)
    SHADOW = (67, 69, 58, 255)
    MID = (85, 85, 74, 255)
    LIT = (107, 106, 92, 255)
    HI = (128, 126, 108, 255)
    BRASS_DK = (76, 66, 40, 255)
    BRASS_MID = (138, 122, 76, 255)
    BRASS_HI = (164, 148, 96, 255)

    base_deg = -95.0  # Aligns 6 spokes directly with master artwork's original spoke orientation

    def ring_poly(n_verts: int, r_base: float, r_mod: float = 0.0, phase_deg: float = 0.0) -> list[tuple[float, float]]:
        pts = []
        for i in range(n_verts):
            ang_d = base_deg + phase_deg + 360.0 * i / n_verts
            ar = math.radians(ang_d)
            # Strictly 60-deg periodic subtle forged-iron organic chamfer modulation
            rr = (r_base + r_mod * math.cos(math.radians(6.0 * (ang_d - base_deg)))) * S
            pts.append((lcx + rr * math.cos(ar), lcy + rr * math.sin(ar)))
        return pts

    # 1. Outer forged cast-iron wheel rim (36-gon faceted gouache silhouette -> zero sterile CAD look!)
    d.polygon(ring_poly(36, 93.0, r_mod=0.55), fill=INK)
    d.polygon(ring_poly(36, 89.8, r_mod=0.45), fill=LIT)
    d.polygon(ring_poly(36, 85.4, r_mod=0.35), fill=MID)
    d.polygon(ring_poly(36, 80.2, r_mod=0.25), fill=SHADOW)
    d.polygon(ring_poly(36, 77.2, r_mod=0.20), fill=INK)

    # 60-deg symmetric worn outer grip-bevel highlights centered midway between spokes
    for k in range(6):
        mid_a = base_deg + k * 60.0 + 30.0
        arc_pts_out = []
        arc_pts_in = []
        for step in range(9):
            u = step / 8.0
            ad = mid_a - 20.0 + 40.0 * u
            ar = math.radians(ad)
            env = math.sin(math.pi * u) ** 0.7
            ro = (89.4 - 0.3 * (1.0 - env)) * S
            ri = (89.4 - (3.8 * env + 0.8)) * S
            arc_pts_out.append((lcx + ro * math.cos(ar), lcy + ro * math.sin(ar)))
            arc_pts_in.append((lcx + ri * math.cos(ar), lcy + ri * math.sin(ar)))
        d.polygon(arc_pts_out + arc_pts_in[::-1], fill=HI)

    # Punch hollow wheel interior (inside inner rim ink lip)
    d.polygon(ring_poly(36, 74.6, r_mod=0.20), fill=(0, 0, 0, 0))

    # 2. 6 Tapered Chamfered Cast-Iron Spokes (strictly 60-deg identical, dual-plane flat gouache bevel!)
    def spoke_quad(ang_d: float, stations: list[tuple[float, float, float]]) -> list[tuple[float, float]]:
        ar = math.radians(ang_d)
        ca, sa = math.cos(ar), math.sin(ar)
        nx, ny = -sa, ca
        left_p, right_p = [], []
        for rad, w_l, w_r in stations:
            rx = lcx + rad * S * ca
            ry = lcy + rad * S * sa
            left_p.append((rx + w_l * S * nx, ry + w_l * S * ny))
            right_p.append((rx + w_r * S * nx, ry + w_r * S * ny))
        return left_p + right_p[::-1]

    for k in range(6):
        ang_d = base_deg + k * 60.0
        # Dark ink contour with flared forged fillets into hub & rim
        d.polygon(spoke_quad(ang_d, [
            (20.0, -12.8, +12.8), (29.0, -9.2, +9.2), (54.0, -7.8, +7.8),
            (69.0, -9.6, +9.6), (78.5, -13.6, +13.6),
        ]), fill=INK)
        # Main spoke cast-iron body
        d.polygon(spoke_quad(ang_d, [
            (21.0, -9.8, +9.8), (30.0, -6.4, +6.4), (54.0, -5.2, +5.2),
            (69.5, -6.8, +6.8), (79.5, -10.4, +10.4),
        ]), fill=MID)
        # Leading lit bevel plane (-n half)
        d.polygon(spoke_quad(ang_d, [
            (22.0, -9.4, +0.4), (30.5, -6.0, +0.4), (54.0, -4.9, +0.3),
            (70.0, -6.5, +0.4), (79.2, -9.8, +0.4),
        ]), fill=LIT)
        # Crisp narrow gouache chamfer ridge highlight on leading edge
        d.polygon(spoke_quad(ang_d, [
            (26.0, -6.8, -3.4), (34.0, -5.2, -2.2), (55.0, -4.3, -1.6),
            (70.5, -5.8, -2.5), (76.0, -7.4, -4.0),
        ]), fill=HI)
        # Trailing shadow bevel plane (+n half)
        d.polygon(spoke_quad(ang_d, [
            (22.0, +0.4, +9.5), (30.5, +0.4, +6.1), (54.0, +0.3, +4.9),
            (70.0, +0.4, +6.5), (79.2, +0.4, +9.8),
        ]), fill=SHADOW)
        # Deep forged fillet shadow tuck at trailing rim corner
        d.polygon(spoke_quad(ang_d, [
            (68.0, +3.2, +6.2), (76.0, +4.2, +9.2), (80.0, +3.6, +10.2),
        ]), fill=DEEP)
        # Forged rim-junction cast-iron boss lug (industrial detail!)
        ar = math.radians(ang_d)
        lx = lcx + 83.2 * S * math.cos(ar)
        ly = lcy + 83.2 * S * math.sin(ar)
        d.ellipse([lx - 4.0 * S, ly - 4.0 * S, lx + 4.0 * S, ly + 4.0 * S], fill=DEEP)
        d.ellipse([lx - 2.6 * S, ly - 2.6 * S, lx + 2.6 * S, ly + 2.6 * S], fill=LIT)
        d.ellipse([lx - 1.4 * S, ly - 1.4 * S, lx + 0.9 * S, ly + 0.9 * S], fill=HI)

    # 3. Chunky Cast-Iron Hub + Tarnished Brass 6-Facet Lock-Nut Collar + Hollow Axle Bore
    d.polygon(ring_poly(18, 25.4, r_mod=0.25), fill=INK)
    d.polygon(ring_poly(18, 22.8, r_mod=0.20), fill=MID)
    # Beveled outer hub ring (60-deg lit chamfer segments)
    d.polygon(ring_poly(18, 21.8, r_mod=0.15), fill=LIT)
    d.polygon(ring_poly(18, 18.2, r_mod=0.10), fill=MID)
    d.polygon(ring_poly(12, 16.0, r_mod=0.0), fill=DEEP)
    # Tarnished brass hex lock-nut collar (`r = 10.6..14.8`)
    d.polygon(ring_poly(6, 15.0, phase_deg=30.0), fill=BRASS_DK)
    d.polygon(ring_poly(6, 13.6, phase_deg=30.0), fill=BRASS_MID)
    d.polygon(ring_poly(6, 12.6, phase_deg=30.0), fill=BRASS_HI)
    d.polygon(ring_poly(6, 11.4, phase_deg=30.0), fill=BRASS_MID)
    # Dark inner bore lip + crisp hollow axle hole (`r = 8.4`)
    d.polygon(ring_poly(18, 10.4), fill=INK)
    d.polygon(ring_poly(18, 8.2), fill=(0, 0, 0, 0))

    # Downsample cleanly 4x -> 1x with Lanczos anti-aliasing
    patch = np.array(im_hi.resize((pw, ph), Image.LANCZOS), dtype=np.float32)

    # 4. Strictly 60-deg rotationally symmetric subtle gouache dry-brush grain!
    py_g, px_g = np.mgrid[0:ph, 0:pw].astype(np.float32)
    dx_g = px_g - (whx - px0)
    dy_g = py_g - (why - py0)
    rr_g = np.hypot(dx_g, dy_g)
    th_g = np.arctan2(dy_g, dx_g)
    # Smooth 6-fold periodic painterly mottling (zero angular seam anywhere!)
    grain = (
        2.6 * np.sin(0.32 * rr_g + 6.0 * th_g) * np.cos(0.17 * rr_g - 12.0 * th_g)
        + 1.9 * np.cos(0.55 * rr_g - 18.0 * th_g + 0.7)
        + 1.4 * np.sin(0.92 * rr_g + 24.0 * th_g + 1.3)
    )
    opaque = patch[..., 3] > 24.0
    for ch, sc_c in enumerate((1.0, 0.98, 0.88)):
        patch[..., ch] = np.where(opaque, np.clip(patch[..., ch] + grain * sc_c, 0.0, 255.0), patch[..., ch])

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[py0:py0 + ph, px0:px0 + pw] = np.clip(np.round(patch), 0, 255).astype(np.uint8)
    return out


def make_tether_segment(W: int, H: int, variant: int = 0) -> np.ndarray:
    """One rigid 112.0px horizontal (+X) hand-painted Mega Crit forged-iron chain segment starting at
    `TETHER_PIVOT = (440.0, 620.0)` and extending to `(552.0, 620.0)` with +/-6px interlocking collar overlap.
    Shows 2 heavy forged links: one wide hollow face-on link (transparent cutout!) interlocked with one
    narrow beveled edge-on connecting link, with subtle weathered wear variations across `variant = 0..6`."""
    tx, ty = TETHER_PIVOT
    px0, py0 = int(tx) - 24, int(ty) - 32
    pw, ph = 168, 64
    S = 4
    ox = (tx - px0) * S
    oy = (ty - py0) * S

    im_hi = Image.new('RGBA', (pw * S, ph * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im_hi)

    # Exact master `chain.png` olive-cast-iron palette + subtle per-link weathered tint drift
    rng = np.random.default_rng(701 + variant * 43)
    dtint = int(rng.integers(-4, 5))
    INK = (42, 46, 36, 255)
    DEEP = (52, 55, 45, 255)
    SHADOW = (61 + dtint // 2, 65 + dtint // 2, 53, 255)
    MID = (82 + dtint, 85 + dtint, 70 + dtint // 2, 255)
    LIT = (106 + dtint, 106 + dtint, 90 + dtint // 2, 255)
    HI = (126 + dtint, 124 + dtint, 104 + dtint // 2, 255)
    RUST = (104, 90, 62, 255)

    def stadium_poly(x_l: float, x_r: float, hh: float, r_end: float, n_arc: int = 8) -> list[tuple[float, float]]:
        pts = []
        # Right semicircle (+X)
        cx_r = x_r - r_end
        for i in range(n_arc + 1):
            a = -0.5 * math.pi + math.pi * i / n_arc
            pts.append((ox + (cx_r + r_end * math.cos(a)) * S, oy + (hh * math.sin(a)) * S))
        # Left semicircle (-X)
        cx_l = x_l + r_end
        for i in range(n_arc + 1):
            a = 0.5 * math.pi + math.pi * i / n_arc
            pts.append((ox + (cx_l + r_end * math.cos(a)) * S, oy + (hh * math.sin(a)) * S))
        return pts

    # ------------------------------------------------- A. Wide Hollow Face-On Forged Link (`lx = -6.5 .. +62.5`)
    # Outer dark ink silhouette
    d.polygon(stadium_poly(-6.5, +62.5, 16.2, 15.0), fill=INK)
    # Main mid forged-iron body
    d.polygon(stadium_poly(-3.8, +59.8, 13.5, 12.6), fill=MID)
    # Upper-edge flat lit bevel plane (clipped cleanly to upper half of ring)
    d.polygon([
        (ox + 2.0 * S, oy - 13.3 * S), (ox + 54.0 * S, oy - 13.3 * S),
        (ox + 59.0 * S, oy - 7.5 * S), (ox + 59.0 * S, oy - 1.0 * S),
        (ox - 3.2 * S, oy - 1.0 * S), (ox - 3.2 * S, oy - 7.5 * S),
    ], fill=LIT)
    # Lower-edge flat shadow bevel plane
    d.polygon([
        (ox - 3.2 * S, oy + 1.5 * S), (ox + 59.0 * S, oy + 1.5 * S),
        (ox + 59.0 * S, oy + 8.5 * S), (ox + 54.0 * S, oy + 13.3 * S),
        (ox + 2.0 * S, oy + 13.3 * S), (ox - 3.2 * S, oy + 8.5 * S),
    ], fill=SHADOW)
    # Crisp Mega Crit weathered chamfer highlight spot on top bar (varied position per variant!)
    hx0 = 6.0 + (variant % 3) * 7.5
    d.polygon([
        (ox + hx0 * S, oy - 13.0 * S), (ox + (hx0 + 24.0) * S, oy - 13.0 * S),
        (ox + (hx0 + 21.0) * S, oy - 9.2 * S), (ox + (hx0 + 2.0) * S, oy - 9.2 * S),
    ], fill=HI)
    # Subtle weathered brass/rust patina fleck on alternate links
    if variant % 2 == 1:
        rx0 = 14.0 + (variant * 5.0) % 18.0
        d.polygon([
            (ox + rx0 * S, oy + 8.0 * S), (ox + (rx0 + 13.0) * S, oy + 8.2 * S),
            (ox + (rx0 + 11.0) * S, oy + 12.6 * S), (ox + (rx0 + 1.5) * S, oy + 12.4 * S),
        ], fill=RUST)
    # Inner dark ink rim around center hole + crisp transparent hollow cutout!
    d.polygon(stadium_poly(+5.5, +50.5, 9.4, 8.6), fill=INK)
    d.polygon(stadium_poly(+8.0, +48.0, 6.9, 6.4), fill=(0, 0, 0, 0))

    # ------------------------------------------------- B. Clasp Occlusion Shadow + Edge-On Connecting Link (`lx = +42 .. +119`)
    # Cast shadow strictly INSIDE the face-on link's right iron bar (clipped to existing link alpha -> ZERO protruding corners!)
    sh_ov = Image.new('RGBA', (pw * S, ph * S), (0, 0, 0, 0))
    shd = ImageDraw.Draw(sh_ov)
    shd.polygon([
        (ox + 48.0 * S, oy - 12.0 * S), (ox + 60.5 * S, oy - 10.5 * S),
        (ox + 60.5 * S, oy + 10.5 * S), (ox + 48.0 * S, oy + 12.0 * S),
    ], fill=(32, 36, 28, 210))
    # Mask shadow strictly onto opaque face-on link pixels
    base_a = np.array(im_hi)[..., 3]
    sh_arr = np.array(sh_ov)
    sh_arr[..., 3] = np.where(base_a > 128, sh_arr[..., 3], 0)
    im_hi.alpha_composite(Image.fromarray(sh_arr, 'RGBA'))
    d = ImageDraw.Draw(im_hi)

    # Edge-on link outer dark ink silhouette (chunky forged iron bar with subtle pinched center waist!)
    edge_outer = [
        (ox + 42.5 * S, oy - 5.2 * S), (ox + 48.0 * S, oy - 8.2 * S), (ox + 62.0 * S, oy - 8.4 * S),
        (ox + 80.0 * S, oy - 7.3 * S), (ox + 98.0 * S, oy - 8.4 * S), (ox + 113.5 * S, oy - 8.2 * S),
        (ox + 119.0 * S, oy - 4.8 * S), (ox + 119.5 * S, oy + 0.0 * S), (ox + 119.0 * S, oy + 4.8 * S),
        (ox + 113.5 * S, oy + 8.2 * S), (ox + 98.0 * S, oy + 8.4 * S), (ox + 80.0 * S, oy + 7.3 * S),
        (ox + 62.0 * S, oy + 8.4 * S), (ox + 48.0 * S, oy + 8.2 * S), (ox + 42.5 * S, oy + 5.2 * S),
        (ox + 41.5 * S, oy + 0.0 * S),
    ]
    d.polygon(edge_outer, fill=INK)
    # Mid iron core
    edge_body = [
        (ox + 44.8 * S, oy - 3.6 * S), (ox + 49.5 * S, oy - 5.8 * S), (ox + 62.0 * S, oy - 6.0 * S),
        (ox + 80.0 * S, oy - 5.0 * S), (ox + 98.0 * S, oy - 6.0 * S), (ox + 112.5 * S, oy - 5.8 * S),
        (ox + 116.8 * S, oy - 3.2 * S), (ox + 116.8 * S, oy + 3.2 * S), (ox + 112.5 * S, oy + 5.8 * S),
        (ox + 98.0 * S, oy + 6.0 * S), (ox + 80.0 * S, oy + 5.0 * S), (ox + 62.0 * S, oy + 6.0 * S),
        (ox + 49.5 * S, oy + 5.8 * S), (ox + 44.8 * S, oy + 3.6 * S),
    ]
    d.polygon(edge_body, fill=MID)
    # Upper beveled lit plane of edge-on link
    d.polygon([
        (ox + 45.4 * S, oy - 3.2 * S), (ox + 49.8 * S, oy - 5.6 * S), (ox + 112.2 * S, oy - 5.6 * S),
        (ox + 116.2 * S, oy - 2.8 * S), (ox + 116.2 * S, oy - 0.3 * S), (ox + 45.4 * S, oy - 0.3 * S),
    ], fill=LIT)
    # Crisp top chamfer highlight chip (varied per variant!)
    ex0 = 54.0 + (variant % 4) * 9.0
    d.polygon([
        (ox + ex0 * S, oy - 5.4 * S), (ox + (ex0 + 26.0) * S, oy - 5.4 * S),
        (ox + (ex0 + 22.0) * S, oy - 2.4 * S), (ox + (ex0 + 2.0) * S, oy - 2.4 * S),
    ], fill=HI)
    # Lower shadow plane of edge-on link
    d.polygon([
        (ox + 45.4 * S, oy + 0.6 * S), (ox + 116.2 * S, oy + 0.6 * S),
        (ox + 116.2 * S, oy + 3.2 * S), (ox + 112.2 * S, oy + 5.6 * S),
        (ox + 49.8 * S, oy + 5.6 * S), (ox + 45.4 * S, oy + 3.2 * S),
    ], fill=SHADOW)
    # Subtle forged central spine groove indicating edge-on oval link thickness
    d.polygon([
        (ox + 64.0 * S, oy - 1.1 * S), (ox + 96.0 * S, oy - 1.1 * S),
        (ox + 94.0 * S, oy + 1.5 * S), (ox + 66.0 * S, oy + 1.5 * S),
    ], fill=DEEP)

    # Downsample cleanly 4x -> 1x
    patch = np.array(im_hi.resize((pw, ph), Image.LANCZOS), dtype=np.float32)

    # Subtle hand-painted dry-brush gouache grain (unique per segment so links never look stamped!)
    opaque = patch[..., 3] > 24.0
    coarse = rng.normal(0.0, 3.8, size=(ph // 3 + 1, pw // 3 + 1)).astype(np.float32)
    coarse = cv2.resize(coarse, (pw, ph), interpolation=cv2.INTER_CUBIC)
    for ch, sc_c in enumerate((1.0, 0.96, 0.86)):
        patch[..., ch] = np.where(opaque, np.clip(patch[..., ch] + coarse * sc_c, 0.0, 255.0), patch[..., ch])

    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[py0:py0 + ph, px0:px0 + pw] = np.clip(np.round(patch), 0, 255).astype(np.uint8)
    return out


def make_wheel_spark(W: int, H: int) -> np.ndarray:
    """Dedicated incandescent wheel-impact spark flash centered on `WHEEL_SPARK_PIVOT = (430.0, 580.0)`.
    Additive, ~180x180px, 4x supersampled anti-aliased: crisp Mega Crit warm-ivory diamond impact core
    + pure-gold additive heat aura + 8 asymmetric slender golden-amber ballistic spark needles."""
    cx, cy = WHEEL_SPARK_PIVOT
    px0, py0 = int(cx) - 104, int(cy) - 104
    pw, ph = 208, 208
    S = 4
    lcx = (cx - px0) * S
    lcy = (cy - py0) * S

    # Pure un-premultiplied incandescent golden halo (falloff ONLY in alpha -> zero muddy fringes!)
    yy, xx = np.mgrid[0:ph, 0:pw].astype(np.float32)
    d2 = ((xx - (cx - px0)) / 42.0) ** 2 + ((yy - (cy - py0)) / 36.0) ** 2
    glow = np.where(d2 < 2.6, np.exp(-2.45 * d2) * 0.70, 0.0)
    halo = np.zeros((ph, pw, 4), dtype=np.uint8)
    halo[..., 0] = 255
    halo[..., 1] = 204
    halo[..., 2] = 104
    halo[..., 3] = np.clip(255.0 * glow, 0, 255).astype(np.uint8)

    fg_hi = Image.new('RGBA', (pw * S, ph * S), (0, 0, 0, 0))
    d = ImageDraw.Draw(fg_hi)

    # 8 asymmetric razor-slender golden-amber ballistic spark needles radiating outward!
    needles = [
        (-164.0, 14.0, 78.0, 2.3, (255, 206, 98, 236)),
        (-128.0, 18.0, 88.0, 2.8, (255, 236, 168, 248)),
        (-86.0,  15.0, 66.0, 2.1, (252, 174, 72, 228)),
        (-42.0,  16.0, 84.0, 2.6, (255, 224, 134, 244)),
        (+8.0,   14.0, 74.0, 2.2, (250, 162, 60, 230)),
        (+48.0,  18.0, 86.0, 2.7, (255, 240, 186, 246)),
        (+108.0, 15.0, 68.0, 2.1, (252, 188, 82, 230)),
        (+152.0, 16.0, 82.0, 2.5, (255, 228, 148, 240)),
    ]
    for ad, r0, r1, hw, col in needles:
        ar = math.radians(ad)
        ca, sa = math.cos(ar), math.sin(ar)
        nx, ny = -sa, ca
        rm = r0 + 0.36 * (r1 - r0)
        d.polygon([
            (lcx + r1 * S * ca, lcy + r1 * S * sa),
            (lcx + (rm * ca + hw * nx) * S, lcy + (rm * sa + hw * ny) * S),
            (lcx + r0 * S * ca, lcy + r0 * S * sa),
            (lcx + (rm * ca - hw * nx) * S, lcy + (rm * sa - hw * ny) * S),
        ], fill=col)

    # 5 tiny detached hot-ember diamond specks
    specks = [
        (-146.0, 86.0, 3.6, (255, 244, 198, 238)),
        (-62.0,  82.0, 3.2, (255, 210, 108, 228)),
        (-14.0,  88.0, 3.8, (255, 248, 212, 242)),
        (+78.0,  84.0, 3.4, (250, 178, 74, 228)),
        (+172.0, 88.0, 3.5, (255, 232, 154, 234)),
    ]
    for ad, rc, sz, col in specks:
        ar = math.radians(ad)
        px = lcx + rc * S * math.cos(ar)
        py = lcy + rc * S * math.sin(ar)
        ca, sa = math.cos(ar), math.sin(ar)
        nx, ny = -sa, ca
        d.polygon([
            (px + sz * 1.5 * S * ca, py + sz * 1.5 * S * sa),
            (px + sz * 0.5 * S * nx, py + sz * 0.5 * S * ny),
            (px - sz * 1.1 * S * ca, py - sz * 1.1 * S * sa),
            (px - sz * 0.5 * S * nx, py - sz * 0.5 * S * ny),
        ], fill=col)

    # Crisp Mega Crit faceted warm-ivory diamond impact core (outer gold + inner incandescent ivory!)
    d.polygon([
        (lcx - 38 * S, lcy - 3 * S), (lcx - 10 * S, lcy - 10 * S),
        (lcx + 2 * S, lcy - 32 * S), (lcx + 11 * S, lcy - 9 * S),
        (lcx + 40 * S, lcy + 2 * S), (lcx + 10 * S, lcy + 10 * S),
        (lcx - 2 * S, lcy + 30 * S), (lcx - 11 * S, lcy + 9 * S),
    ], fill=(255, 218, 122, 240))
    d.polygon([
        (lcx - 22 * S, lcy - 2 * S), (lcx - 6 * S, lcy - 6 * S),
        (lcx + 1 * S, lcy - 20 * S), (lcx + 7 * S, lcy - 5 * S),
        (lcx + 24 * S, lcy + 1 * S), (lcx + 6 * S, lcy + 6 * S),
        (lcx - 1 * S, lcy + 18 * S), (lcx - 7 * S, lcy + 6 * S),
    ], fill=(255, 252, 234, 254))

    fg = fg_hi.resize((pw, ph), Image.LANCZOS)
    base = Image.fromarray(halo, 'RGBA')
    base.alpha_composite(fg)
    out = np.zeros((H, W, 4), dtype=np.uint8)
    out[py0:py0 + ph, px0:px0 + pw] = np.array(base, dtype=np.uint8)
    return out


def main() -> None:
    src = np.array(Image.open(SRC).convert('RGBA'))
    H, W = src.shape[:2]
    assert (H, W) == (1142, 1137), f'Expected 1137x1142 V2 master, got {W}x{H}'
    meta: dict = {}
    parts_saved: dict[str, np.ndarray] = {}

    # Clean stale pre-V8 part PNGs so parts/ stays 100% clean
    for stale in (
        'whistles.png', 'pipes.png', 'coattails.png', 'coat_flaps.png',
        'leg_l.png', 'leg_r.png', 'steam_puff_1.png', 'steam_puff_2.png',
        'chain_slash.png', 'brake_shock.png',
    ):
        sp = PARTS / stale
        if sp.exists():
            sp.unlink()

    src_blank_dial = inpaint_dial_blank(src)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    r_s = src[..., 0].astype(np.float32)
    g_s = src[..., 1].astype(np.float32)
    b_s = src[..., 2].astype(np.float32)

    # ------------------------------------------------------------------ 1. Head & Neck
    m_head = poly_mask((H, W), [
        (414, 136), (540, 136), (594, 212), (618, 276), (636, 308),
        (606, 344), (566, 354), (558, 336), (536, 374), (518, 396),
        (472, 396), (434, 340), (430, 356), (416, 334), (414, 274),
    ])
    head_raw = feather_cut(src, m_head, 0.75)
    head_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    hd = ImageDraw.Draw(head_bg)
    hd.ellipse([518, 294, 588, 368], fill=(42, 42, 44, 255))
    head_bg.alpha_composite(Image.fromarray(head_raw, 'RGBA'))
    head_im = np.array(head_bg, dtype=np.uint8)
    save_cropped('head', head_im, meta)
    parts_saved['head'] = head_im

    m_neck = poly_mask((H, W), [
        (522, 278), (642, 274), (656, 336), (620, 390), (528, 392),
    ])
    neck_raw = feather_cut(src, m_neck, 0.75)
    neck_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    nd = ImageDraw.Draw(neck_bg)
    nd.polygon([(516, 286), (648, 282), (646, 396), (522, 398)], fill=(64, 66, 68, 255))
    nd.polygon([(534, 338), (642, 326), (644, 396), (534, 398)], fill=(44, 46, 48, 255))
    for rx_rib in (552, 574, 596, 618):
        nd.arc([rx_rib - 36, 288, rx_rib + 36, 396], start=300, end=70, fill=(38, 40, 42, 255), width=5)
    neck_bg.alpha_composite(Image.fromarray(neck_raw, 'RGBA'))
    neck_im = np.array(neck_bg, dtype=np.uint8)
    save_cropped('neck', neck_im, meta)
    parts_saved['neck'] = neck_im

    # ------------------------------------------------------------------ 2. Split Twin Curved Brass Pipes (`pipe_l` & `pipe_r`)
    # Cut cleanly above the dark-iron upper torso ridge so zero dark horizontal sliver bleeds between pipe legs!
    m_back_cut = poly_mask((H, W), [
        (604, 266), (656, 268), (710, 278), (766, 288), (818, 298), (818, 338), (604, 338),
    ])
    # Right curved pipe sits cleanly IN FRONT of left pipe's right stem at x >= 696!
    m_pipe_r = poly_mask((H, W), [
        (694, 258), (702, 212), (722, 182), (758, 176), (792, 192),
        (812, 232), (814, 306), (774, 306), (770, 270), (732, 264), (694, 274),
    ])
    m_pipe_r = cv2.bitwise_and(m_pipe_r, cv2.bitwise_not(m_back_cut))
    # Exclude interior dark-iron gap between the two stems of pipe_r (`x=730..774, y>220`)
    m_pipe_r = cv2.bitwise_and(m_pipe_r, cv2.bitwise_not(poly_mask((H, W), [(730, 236), (774, 236), (774, 320), (730, 320)])))
    pipe_r_raw = feather_cut(src, m_pipe_r, 0.7)
    pr_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    prd = ImageDraw.Draw(pr_bg)
    prd.polygon([(696, 258), (728, 258), (730, 322), (696, 322)], fill=(124, 110, 68, 255))
    prd.polygon([(776, 272), (806, 272), (806, 336), (776, 336)], fill=(112, 98, 60, 255))
    pr_bg.alpha_composite(Image.fromarray(pipe_r_raw, 'RGBA'))
    pipe_r_im = np.array(pr_bg, dtype=np.uint8)
    save_cropped('pipe_r', pipe_r_im, meta)
    parts_saved['pipe_r'] = pipe_r_im

    # Left curved pipe (behind pipe_r where right stem tucks behind pipe_r's left stem!)
    m_pipe_l = poly_mask((H, W), [
        (610, 274), (614, 224), (636, 186), (674, 184), (702, 210),
        (706, 248), (696, 274), (610, 274),
    ])
    m_pipe_l = cv2.bitwise_and(m_pipe_l, cv2.bitwise_not(m_back_cut))
    m_pipe_l = cv2.bitwise_and(m_pipe_l, cv2.bitwise_not(m_pipe_r))
    m_pipe_l = cv2.bitwise_and(m_pipe_l, cv2.bitwise_not(poly_mask((H, W), [(646, 234), (676, 234), (676, 310), (646, 310)])))
    pipe_l_raw = feather_cut(src, m_pipe_l, 0.7)
    pl_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    pld = ImageDraw.Draw(pl_bg)
    pld.polygon([(616, 260), (646, 260), (648, 314), (618, 314)], fill=(124, 110, 68, 255))
    # Complete right stem smoothly tucked behind pipe_r & torso!
    pld.polygon([(674, 224), (700, 224), (702, 312), (676, 312)], fill=(104, 90, 54, 255))
    pld.polygon([(676, 228), (686, 228), (688, 308), (678, 308)], fill=(134, 120, 74, 255))
    pl_bg.alpha_composite(Image.fromarray(pipe_l_raw, 'RGBA'))
    pipe_l_im = np.array(pl_bg, dtype=np.uint8)
    save_cropped('pipe_l', pipe_l_im, meta)
    parts_saved['pipe_l'] = pipe_l_im

    # ------------------------------------------------------------------ 3. Split Independent Pauldrons (`pauldron_l`, `pauldron_r`)
    # 3a. Left weathered-brass pauldron (`pivot = (468, 396)`, child of `torso`)
    m_pl = poly_mask((H, W), [
        (466, 352), (484, 384), (486, 476), (470, 466),
        (450, 438), (436, 404), (434, 384), (446, 368),
    ])
    # Exclude jaw/faceplate overlapping top-right corner of pauldron_l
    m_jaw_excl = poly_mask((H, W), [
        (454, 344), (506, 344), (506, 394), (474, 396), (458, 372),
    ])
    m_pl = cv2.bitwise_and(m_pl, cv2.bitwise_not(m_jaw_excl))
    pl_raw = feather_cut(src, m_pl, 0.7)
    # Paint clean brass top-inner tab tucked seamlessly behind jaw & over torso edge
    pl_pad = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    plpd = ImageDraw.Draw(pl_pad)
    plpd.polygon([(454, 362), (484, 366), (488, 470), (466, 456), (442, 402)], fill=(118, 98, 62, 255))
    pl_pad.alpha_composite(Image.fromarray(pl_raw, 'RGBA'))
    pauldron_l_im = np.array(pl_pad, dtype=np.uint8)
    save_cropped('pauldron_l', pauldron_l_im, meta)
    parts_saved['pauldron_l'] = pauldron_l_im

    # 3b. Right weathered-brass pauldron (`pivot = (764, 336)`, child of `torso`, capping `arm_r_upper`!)
    m_pr = poly_mask((H, W), [
        (734, 286), (784, 294), (822, 308), (830, 326), (826, 344),
        (812, 344), (794, 368), (780, 402), (774, 444), (754, 446),
        (734, 408), (720, 368), (722, 326),
    ])
    # Exclude iron upper-arm cylinder emerging from under the outer brass lip (`x > 792, y > 342`)
    m_pr_arm_excl = poly_mask((H, W), [
        (816, 342), (850, 342), (850, 450), (776, 446), (784, 388), (796, 358),
    ])
    m_pr = cv2.bitwise_and(m_pr, cv2.bitwise_not(m_pr_arm_excl))
    pr_raw = feather_cut(src, m_pr, 0.7)
    pr_pad = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    prpd = ImageDraw.Draw(pr_pad)
    # Clean dark-iron under-rim shadow inside the pauldron arch
    prpd.polygon([(744, 314), (818, 316), (822, 344), (774, 442), (756, 438)], fill=(44, 46, 50, 255))
    pr_pad.alpha_composite(Image.fromarray(pr_raw, 'RGBA'))
    pauldron_r_im = np.array(pr_pad, dtype=np.uint8)
    save_cropped('pauldron_r', pauldron_r_im, meta)
    parts_saved['pauldron_r'] = pauldron_r_im

    # ------------------------------------------------------------------ 4. 2.5D Circular Brass Dial Housing (`dial_housing` on `dial_mount`!)
    # Outer brass bezel center `(605, 525)`, rx=97.5, ry=95.0 (captures full 3D brass thickness with zero grey bleed!)
    m_dial = ellipse_mask((H, W), 605.0, 525.0, 97.5, 95.0)
    # Guard outer rim against dark plum coat or cool grey chest bleed outside bezel contour
    rad_d = np.hypot((xx - 605.0) / 96.5, (yy - 525.0) / 94.0)
    # Only clip cool grey chest pixels strictly on the extreme outer 3px skirt if saturated-low & dark
    is_outer_chest = (rad_d > 0.96) & ((r_s - b_s) < 12.0) & (r_s < 96.0)
    m_dial[is_outer_chest] = 0
    dial_im = feather_cut(src_blank_dial, m_dial, 0.65)
    save_cropped('dial_housing', dial_im, meta)
    parts_saved['dial_housing'] = dial_im

    # ------------------------------------------------------------------ 5. Torso (Iron Boiler Chest + Waist + Pelvis, with clean backing behind dial & pauldrons!)
    m_torso = poly_mask((H, W), [
        (596, 274), (664, 272), (736, 288), (764, 304), (776, 444),
        (766, 514), (748, 524), (676, 524), (686, 564), (682, 608),
        (706, 654), (718, 690), (718, 728), (688, 748), (626, 748),
        (576, 718), (572, 668), (566, 616), (528, 594), (514, 538),
        (514, 480), (484, 470), (482, 396), (526, 396), (558, 382),
        (610, 376), (648, 330), (636, 294),
    ])
    m_collar_open = poly_mask((H, W), [
        (534, 286), (628, 288), (644, 328), (612, 378), (540, 384),
    ])
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(m_collar_open))
    # Exclude dial_housing, pauldron_l, and pauldron_r so torso has zero double-painted rims!
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(ellipse_mask((H, W), 605.0, 525.0, 91.0, 89.0)))
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(m_pl))
    m_torso = cv2.bitwise_and(m_torso, cv2.bitwise_not(m_pr))

    torso_raw = feather_cut(src_blank_dial, m_torso, 0.75)
    torso_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    td = ImageDraw.Draw(torso_bg)
    # Dark interior behind collar opening
    td.ellipse([540, 282, 648, 384], fill=(34, 36, 40, 255))
    # Clean weathered dark-iron shoulder backing strictly INSIDE torso silhouette behind `pauldron_l` & `pauldron_r`!
    td.polygon([(466, 382), (506, 382), (512, 476), (482, 470)], fill=(66, 68, 72, 255))
    td.polygon([(718, 294), (776, 304), (774, 434), (736, 452), (714, 360)], fill=(62, 64, 68, 255))
    td.polygon([(744, 312), (778, 318), (774, 432), (744, 434)], fill=(48, 50, 54, 255))
    # Clean weathered dark-iron boiler chest backing behind `dial_housing` (100% seamless under +/-6px 2.5D parallax!)
    td.polygon([(504, 420), (708, 420), (712, 578), (682, 616), (566, 616), (512, 540)], fill=(70, 74, 78, 255))
    td.polygon([(508, 422), (642, 422), (586, 540), (510, 536)], fill=(86, 90, 94, 255))
    td.polygon([(632, 472), (708, 464), (704, 578), (674, 614), (582, 614)], fill=(58, 60, 64, 255))
    # Compact inner shadow strictly inside r=74 (< bezel 95 - 6px shift) so shifting dial NEVER reveals dark crescent!
    td.ellipse([605 - 72, 525 - 70, 605 + 72, 525 + 70], fill=(48, 50, 54, 255))
    torso_bg.alpha_composite(Image.fromarray(torso_raw, 'RGBA'))
    torso_im = np.array(torso_bg, dtype=np.uint8)
    save_cropped('torso', torso_im, meta)
    parts_saved['torso'] = torso_im

    # ------------------------------------------------------------------ 6. Live Track 1 Gauge Needle
    needle_im = make_gauge_needle(W, H)
    save_cropped('gauge_needle', needle_im, meta)
    parts_saved['gauge_needle'] = needle_im

    # ------------------------------------------------------------------ 7. 3 Independent Tattered Plum Coat Panels (`coat_back`, `coat_l`, `coat_r`)
    # 7a. `coat_back` (dark dusty-plum inner hem strictly between legs, pelvis excluded so zero double-pelvis!)
    m_coat_back = poly_mask((H, W), [
        (556, 718), (744, 718), (766, 796), (722, 804), (696, 774),
        (666, 806), (620, 806), (590, 776), (558, 804), (542, 788),
    ])
    m_leg_l_cut = poly_mask((H, W), [(536, 686), (618, 706), (556, 816), (488, 810)])
    m_leg_r_cut = poly_mask((H, W), [(690, 694), (758, 694), (796, 816), (726, 816)])
    m_pelvis_cut = poly_mask((H, W), [(572, 660), (718, 660), (716, 738), (688, 748), (626, 748), (576, 720)])
    m_coat_back = cv2.bitwise_and(m_coat_back, cv2.bitwise_not(m_leg_l_cut))
    m_coat_back = cv2.bitwise_and(m_coat_back, cv2.bitwise_not(m_leg_r_cut))
    m_coat_back = cv2.bitwise_and(m_coat_back, cv2.bitwise_not(m_pelvis_cut))
    coat_back_raw = feather_cut(src, m_coat_back, 0.75)
    cb_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cbd = ImageDraw.Draw(cb_bg)
    # Tapered pure dark dusty-plum inner backing strictly under pelvis/crotch (zero horizontal stripe over thighs!)
    cbd.polygon([
        (580, 668), (718, 668), (732, 766), (694, 768), (650, 778), (594, 768), (568, 764),
    ], fill=(64, 45, 52, 255))
    cb_bg.alpha_composite(Image.fromarray(coat_back_raw, 'RGBA'))
    coat_back_im = np.array(cb_bg, dtype=np.uint8)
    save_cropped('coat_back', coat_back_im, meta)
    parts_saved['coat_back'] = coat_back_im

    # 7b. `coat_l` (front-left tattered plum hip flap, independent 2-bone chain!)
    m_coat_l = poly_mask((H, W), [
        (514, 566), (568, 594), (576, 650), (564, 684), (546, 720),
        (522, 756), (512, 750), (516, 652),
    ])
    m_coat_l = cv2.bitwise_and(m_coat_l, cv2.bitwise_not(ellipse_mask((H, W), 605.0, 525.0, 91.0, 91.0)))
    coat_l_raw = feather_cut(src, m_coat_l, 0.75)
    cl_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    cld = ImageDraw.Draw(cl_bg)
    cld.polygon([(520, 558), (566, 576), (568, 636), (522, 636)], fill=(104, 72, 78, 255))
    cl_bg.alpha_composite(Image.fromarray(coat_l_raw, 'RGBA'))
    coat_l_im = np.array(cl_bg, dtype=np.uint8)
    save_cropped('coat_l', coat_l_im, meta)
    parts_saved['coat_l'] = coat_l_im

    # 7c. `coat_r` (sweeping right tattered plum coat tail, independent 2-bone chain!)
    m_coat_r = poly_mask((H, W), [
        (666, 514), (758, 514), (792, 620), (814, 696), (840, 796),
        (834, 808), (790, 764), (772, 778), (748, 742), (714, 696),
        (686, 620), (668, 574),
    ])
    m_wheel_excl = circle_mask((H, W), WHEEL_HUB[0], WHEEL_HUB[1], 92.5)
    m_coat_r = cv2.bitwise_and(m_coat_r, cv2.bitwise_not(ellipse_mask((H, W), 605.0, 525.0, 91.5, 92.0)))
    m_coat_r = cv2.bitwise_and(m_coat_r, cv2.bitwise_not(m_wheel_excl))
    is_wheel_gray = (xx > 806) & (yy > 615) & (yy < 785) & ((r_s - g_s) < 9.0)
    m_coat_r[is_wheel_gray] = 0
    coat_r_raw = feather_cut(src, m_coat_r, 0.75)
    cr_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    crd = ImageDraw.Draw(cr_bg)
    crd.polygon([(674, 504), (754, 506), (784, 608), (694, 616)], fill=(100, 68, 74, 255))
    crd.polygon([(780, 622), (818, 706), (826, 774), (774, 748)], fill=(94, 64, 70, 255))
    cr_bg.alpha_composite(Image.fromarray(coat_r_raw, 'RGBA'))
    coat_r_im = np.array(cr_bg, dtype=np.uint8)
    save_cropped('coat_r', coat_r_im, meta)
    parts_saved['coat_r'] = coat_r_im

    # ------------------------------------------------------------------ 8. Left Arm (`arm_l_upper`, `arm_l_forearm`) + Floor Quadrant + Lever
    # 8a. Left Dusty-Plum Upper Sleeve (`arm_l_sh=(452,412) -> arm_l_el=(380,538)`)
    m_alu = poly_mask((H, W), [
        (434, 404), (476, 444), (488, 496), (446, 560), (410, 580),
        (366, 580), (364, 492), (394, 464),
    ])
    m_cuff_l_excl = poly_mask((H, W), [
        (320, 468), (366, 488), (378, 540), (368, 594), (320, 594),
    ])
    m_alu = cv2.bitwise_and(m_alu, cv2.bitwise_not(m_cuff_l_excl))
    alu_raw = feather_cut(src, m_alu, 0.75)
    alu_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ald = ImageDraw.Draw(alu_bg)
    ald.ellipse([420, 384, 492, 464], fill=(96, 66, 74, 255))
    # Seamless rounded dusty-plum elbow ball cap centered EXACTLY on ARM_L_EL (380, 538)!
    ex_l, ey_l = ARM_L_EL
    ald.ellipse([ex_l - 42, ey_l - 42, ex_l + 42, ey_l + 42], fill=(78, 54, 62, 255))
    ald.ellipse([ex_l - 38, ey_l - 38, ex_l + 38, ey_l + 38], fill=(94, 64, 72, 255))
    alu_bg.alpha_composite(Image.fromarray(alu_raw, 'RGBA'))
    alu_im = np.array(alu_bg, dtype=np.uint8)
    save_cropped('arm_l_upper', alu_im, meta)
    parts_saved['arm_l_upper'] = alu_im

    # 8b-e. Floor Quadrant Back/Front, Crimson Lever, Protruding T-Grip End-Cap
    m_lb_back = poly_mask((H, W), [
        (170, 992), (174, 948), (198, 908), (234, 882), (274, 874),
        (280, 902), (254, 942), (222, 992),
    ])
    is_red_shaft = (r_s > 110.0) & ((r_s - g_s) > 32.0) & (yy < 906)
    m_lb_back[is_red_shaft] = 0
    lb_back_raw = feather_cut(src, m_lb_back, 0.7)
    lbb_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lbbd = ImageDraw.Draw(lbb_bg)
    lbbd.chord([184, 878, 376, 1068], start=180, end=360, fill=(36, 36, 38, 255))
    lbb_bg.alpha_composite(Image.fromarray(lb_back_raw, 'RGBA'))
    lb_back_im = np.array(lbb_bg, dtype=np.uint8)
    lb_back_im[992:, :, 3] = 0
    save_cropped('lever_base_back', lb_back_im, meta)
    parts_saved['lever_base_back'] = lb_back_im

    m_lb_front = poly_mask((H, W), [
        (206, 992), (212, 956), (234, 916), (266, 888), (298, 874),
        (338, 876), (376, 898), (398, 932), (404, 992),
    ])
    m_lb_front[is_red_shaft] = 0
    lb_front_raw = feather_cut(src, m_lb_front, 0.7)
    save_cropped('lever_base', lb_front_raw, meta)
    parts_saved['lever_base'] = lb_front_raw

    m_lever_shaft = poly_mask((H, W), [(200, 604), (232, 604), (282, 894), (248, 896)])
    m_lever_shaft_clean = m_lever_shaft.copy()
    m_lever_shaft_clean[(yy < 616) & ((r_s - g_s) < 22.0)] = 0
    m_lever_shaft_clean[(yy > 882) & ((r_s - g_s) < 24.0)] = 0
    lever_shaft_raw = feather_cut(src, m_lever_shaft_clean, 0.65)
    lever_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    lvd = ImageDraw.Draw(lever_bg)
    px0, py0 = LEVER_GRIP
    px1, py1 = LEVER_PIVOT[0], LEVER_PIVOT[1] + 4.0
    dx_v, dy_v = px1 - px0, py1 - py0
    L_v = math.hypot(dx_v, dy_v)
    nx_v, ny_v = -dy_v / L_v, dx_v / L_v

    def shaft_quad(w_left: float, w_right: float, t0: float = 0.0, t1: float = 1.0):
        ax, ay = px0 + dx_v * t0, py0 + dy_v * t0
        bx, by = px0 + dx_v * t1, py0 + dy_v * t1
        return [
            (ax + nx_v * w_left, ay + ny_v * w_left),
            (ax + nx_v * w_right, ay + ny_v * w_right),
            (bx + nx_v * w_right, by + ny_v * w_right),
            (bx + nx_v * w_left, by + ny_v * w_left),
        ]

    lvd.polygon(shaft_quad(-13.5, +13.5), fill=(72, 26, 22, 255))
    lvd.polygon(shaft_quad(-10.5, +10.5), fill=(138, 42, 34, 255))
    lvd.polygon(shaft_quad(-10.5, -1.5), fill=(166, 56, 44, 255))
    lvd.polygon(shaft_quad(+3.5, +10.5), fill=(104, 30, 26, 255))
    lvd.polygon([
        (170, 550), (254, 547), (264, 554), (266, 574), (254, 581), (170, 578), (163, 569), (164, 556),
    ], fill=(74, 26, 22, 255))
    lvd.polygon([
        (173, 552), (252, 550), (260, 556), (261, 572), (252, 578), (173, 575), (167, 568), (168, 557),
    ], fill=(146, 44, 36, 255))
    lvd.polygon([(174, 552), (250, 550), (254, 559), (171, 561)], fill=(180, 64, 52, 255))
    lvd.polygon([(172, 569), (252, 571), (250, 578), (173, 575)], fill=(104, 30, 26, 255))
    lever_bg.alpha_composite(Image.fromarray(lever_shaft_raw, 'RGBA'))
    lever_im = np.array(lever_bg, dtype=np.uint8)
    save_cropped('brake_lever', lever_im, meta)
    parts_saved['brake_lever'] = lever_im

    m_grip_cap = poly_mask((H, W), [(225, 545), (272, 545), (274, 582), (226, 583)])
    is_grip_red = (r_s > 92.0) & ((r_s - g_s) > 20.0) & ((r_s - b_s) > 22.0)
    m_grip_cap[~is_grip_red] = 0
    m_grip_cap = cv2.morphologyEx(m_grip_cap, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    grip_cap_im = feather_cut(src, m_grip_cap, 0.55)
    save_cropped('lever_grip_cap', grip_cap_im, meta)
    parts_saved['lever_grip_cap'] = grip_cap_im

    # 8f. Left Iron Gauntlet Cuff + Blocky Fist (`arm_l_forearm`)
    m_alf = poly_mask((H, W), [
        (364, 480), (382, 538), (370, 594), (350, 602), (278, 594),
        (252, 610), (206, 616), (190, 604), (156, 600), (136, 564),
        (146, 514), (204, 502), (242, 502), (262, 492), (332, 466),
    ])
    m_alf_clean = m_alf.copy()
    m_alf_clean[m_grip_cap > 0] = 0
    m_alf_clean[(yy > 596) & (xx > 196) & (xx < 236) & ((r_s - g_s) > 20.0)] = 0
    alf_raw = feather_cut(src, m_alf_clean, 0.7)
    alf_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    afd = ImageDraw.Draw(alf_bg)
    afd.polygon([(218, 540), (282, 540), (280, 588), (218, 588)], fill=(48, 50, 52, 255))
    # Rounded dark-iron gauntlet cuff mouth interior centered cleanly near ARM_L_EL (380, 538)
    afd.ellipse([334, 492, 384, 586], fill=(54, 56, 60, 255))
    alf_bg.alpha_composite(Image.fromarray(alf_raw, 'RGBA'))
    alf_im = np.array(alf_bg, dtype=np.uint8)
    save_cropped('arm_l_forearm', alf_im, meta)
    parts_saved['arm_l_forearm'] = alf_im

    # ------------------------------------------------------------------ 9. ZERO-CRACK Right Armored Arm (`arm_r_upper`, `arm_r_forearm`, `brake_wheel`, `chain`)
    ex_r, ey_r = ARM_R_EL  # (914.0, 440.0) — EXACT geometric bend center!

    # 9a. `arm_r_upper` with seamless rotationally-invariant circular dark-iron elbow drum centered at (914, 440)!
    m_aru = poly_mask((H, W), [
        (786, 344), (824, 346), (918, 396), (924, 412), (870, 466),
        (850, 466), (776, 438), (780, 388),
    ])
    # Cleanly exclude the diagonal forearm elbow-cop seam `(916, 396) -> (864, 458)`
    m_elb_r_excl = poly_mask((H, W), [
        (916, 386), (976, 412), (966, 490), (862, 488), (864, 456), (914, 398),
    ])
    m_aru = cv2.bitwise_and(m_aru, cv2.bitwise_not(m_elb_r_excl))
    aru_raw = feather_cut(src, m_aru, 0.7)
    aru_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    ard = ImageDraw.Draw(aru_bg)
    # Clean dark-iron shoulder plug tucked invisibly inside `pauldron_r`!
    ard.polygon([(764, 346), (824, 352), (818, 440), (764, 430)], fill=(60, 62, 66, 255))
    # Bridge upper-arm cylinder walls smoothly tangent into the exact R=39 elbow drum centered on (914, 440)!
    ard.polygon([(856, 376), (926, 404), (904, 476), (846, 456)], fill=(54, 56, 60, 255))
    _draw_iron_joint_ball(ard, ex_r, ey_r, 39.0, pin_r=8.0)
    aru_bg.alpha_composite(Image.fromarray(aru_raw, 'RGBA'))
    aru_im = np.array(aru_bg, dtype=np.uint8)
    save_cropped('arm_r_upper', aru_im, meta)
    parts_saved['arm_r_upper'] = aru_im

    # 9b. `arm_r_forearm` — JAGGED UPPER HORN WING TRIMMED into a seamless rounded beveled iron elbow-cop centered at (914, 440)!
    m_arf = poly_mask((H, W), [
        (876, 440), (892, 408), (924, 396), (958, 416), (966, 444),
        (966, 488), (990, 508), (972, 578), (974, 636), (948, 658),
        (890, 660), (854, 644), (848, 608), (856, 580), (886, 566),
        (878, 502), (884, 476), (874, 454),
    ])
    # Clip EVERYTHING above `y = ey_r + 14` (the upper elbow cap zone) cleanly to a true circle R=41.5 around ARM_R_EL!
    # Also smoothly trim the inner-left elbow corner `(x < ex_r - 36, y < ey_r + 36)` so -70 deg bend has ZERO step!
    r_from_el = np.hypot(xx - ex_r, yy - ey_r)
    m_arf[(yy < ey_r + 16.0) & (r_from_el > 41.5)] = 0
    # Exclude wheel rim slivers peeking past thumb & lower right pinky
    m_arf_wheel_cut = poly_mask((H, W), [(838, 608), (864, 608), (872, 644), (874, 664), (838, 664)])
    m_arf_wheel_cut2 = poly_mask((H, W), [(954, 632), (988, 632), (988, 668), (946, 668)])
    m_arf = cv2.bitwise_and(m_arf, cv2.bitwise_not(m_arf_wheel_cut))
    m_arf = cv2.bitwise_and(m_arf, cv2.bitwise_not(m_arf_wheel_cut2))
    arf_raw = feather_cut(src, m_arf, 0.7)

    arf_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    arfd = ImageDraw.Draw(arf_bg)
    # Rounded beveled forged-iron elbow-cop cap centered EXACTLY on ARM_R_EL (914, 440) (r=40.0px)!
    arfd.ellipse([ex_r - 40.0, ey_r - 40.0, ex_r + 40.0, ey_r + 40.0], fill=(42, 44, 48, 255))
    arfd.ellipse([ex_r - 37.0, ey_r - 37.0, ex_r + 37.0, ey_r + 37.0], fill=(78, 80, 84, 255))
    # Bridge smoothly from the circular elbow-cop into the vertical forearm cylinder (`x=880..958, y=440..500`)
    arfd.polygon([(ex_r - 36, ey_r + 6), (ex_r + 38, ey_r + 6), (960, 494), (882, 494)], fill=(66, 68, 72, 255))
    arf_bg.alpha_composite(Image.fromarray(arf_raw, 'RGBA'))
    arf_im = np.array(arf_bg, dtype=np.uint8)
    save_cropped('arm_r_forearm', arf_im, meta)
    parts_saved['arm_r_forearm'] = arf_im

    # 9c. V9 100% Seamless 60-deg Symmetric Hand-Painted 6-Spoke Cast-Iron Brake Wheel (`brake_wheel`)
    whx, why = WHEEL_HUB
    wheel_circ = make_seamless_brake_wheel(W, H)
    save_cropped('brake_wheel', wheel_circ, meta)

    M_back = np.array([[WHEEL_PERSP_SX, 0.0, whx * (1.0 - WHEEL_PERSP_SX)], [0.0, 1.0, 0.0]], dtype=np.float32)
    wheel_ell = cv2.warpAffine(wheel_circ, M_back, (W, H), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    parts_saved['brake_wheel'] = wheel_ell

    # 9d. Hanging Forged Iron Chain (`chain`)
    m_chain = poly_mask((H, W), [(912, 758), (938, 758), (944, 902), (904, 902), (908, 788)])
    m_chain[(yy < 790) & ((xx < 914) | (xx > 935))] = 0
    chain_raw = feather_cut(src, m_chain, 0.65)
    chain_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    chd = ImageDraw.Draw(chain_bg)
    chd.arc([915, 760, 933, 794], start=180, end=360, fill=(68, 66, 56, 255), width=7)
    chd.arc([917, 762, 931, 792], start=180, end=360, fill=(118, 116, 94, 255), width=4)
    chain_bg.alpha_composite(Image.fromarray(chain_raw, 'RGBA'))
    chain_im = np.array(chain_bg, dtype=np.uint8)
    save_cropped('chain', chain_im, meta)
    parts_saved['chain'] = chain_im

    # ------------------------------------------------------------------ 10. 6 CRISP RIGID ARMORED LEG SEGMENTS (ZERO RUBBER SPAGHETTI!)
    # 10a. Front/Left Thigh (`thigh_l`: hip (580, 704) -> painted knee crease (498, 804)..(556, 834))
    is_plum_l = (yy < 756) & ((r_s - g_s) > 10.0)
    m_thigh_l = poly_mask((H, W), [
        (552, 682), (620, 702), (612, 748), (558, 824), (550, 832),
        (498, 804), (502, 774),
    ])
    m_thigh_l[is_plum_l] = 0
    thigh_l_raw = feather_cut(src, m_thigh_l, 0.7)
    thl_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    thld = ImageDraw.Draw(thl_bg)
    # Hip socket ball cap tucked under pelvis & coat_l
    thld.ellipse([546, 672, 616, 738], fill=(72, 74, 78, 255))
    # Forged dark-iron mechanical knee ball centered EXACTLY on KNEE_L (526, 818)!
    _draw_iron_joint_ball(thld, KNEE_L[0], KNEE_L[1], 28.0, pin_r=6.5)
    thl_bg.alpha_composite(Image.fromarray(thigh_l_raw, 'RGBA'))
    thigh_l_im = np.array(thl_bg, dtype=np.uint8)
    save_cropped('thigh_l', thigh_l_im, meta)
    parts_saved['thigh_l'] = thigh_l_im

    # 10b. Front/Left Shin (`shin_l`: knee crease (498, 804)..(556, 834) -> ankle socket inside boot cuff!)
    m_shin_l = poly_mask((H, W), [
        (494, 802), (558, 832), (558, 898), (500, 898), (492, 822),
    ])
    # Trim any sharp protruding knee corner cleanly around KNEE_L so +45 deg bend has zero wing!
    m_shin_l[(yy < KNEE_L[1] + 6.0) & (np.hypot(xx - KNEE_L[0], yy - KNEE_L[1]) > 29.5)] = 0
    shin_l_raw = feather_cut(src, m_shin_l, 0.7)
    shl_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    shld = ImageDraw.Draw(shl_bg)
    # Rounded knee-cop top backing fitting cleanly around KNEE_L (526, 818)
    shld.ellipse([KNEE_L[0] - 25, KNEE_L[1] - 23, KNEE_L[0] + 25, KNEE_L[1] + 25], fill=(64, 66, 70, 255))
    # Tapered iron shin extension + rounded ankle ball plug tucked deep INSIDE boot_l cuff around ANKLE_L (534, 932)!
    shld.polygon([(508, 886), (556, 886), (558, 934), (510, 934)], fill=(58, 60, 64, 255))
    _draw_iron_joint_ball(shld, ANKLE_L[0], ANKLE_L[1], 24.0, pin_r=0.0)
    shl_bg.alpha_composite(Image.fromarray(shin_l_raw, 'RGBA'))
    shin_l_im = np.array(shl_bg, dtype=np.uint8)
    save_cropped('shin_l', shin_l_im, meta)
    parts_saved['shin_l'] = shin_l_im

    # 10c. Front/Left Rigid Blocky Cast-Iron Boot (`boot_l`, drawn IN FRONT of `shin_l`!)
    m_boot_l = poly_mask((H, W), [
        (494, 892), (578, 886), (584, 992), (442, 992), (442, 944), (504, 922),
    ])
    boot_l_raw = feather_cut(src, m_boot_l, 0.65)
    btl_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    btld = ImageDraw.Draw(btl_bg)
    btld.polygon([(502, 894), (572, 890), (572, 916), (504, 916)], fill=(44, 44, 48, 255))
    btl_bg.alpha_composite(Image.fromarray(boot_l_raw, 'RGBA'))
    boot_l_im = np.array(btl_bg, dtype=np.uint8)
    save_cropped('boot_l', boot_l_im, meta)
    parts_saved['boot_l'] = boot_l_im

    # 10d. Back/Right Thigh (`thigh_r`: hip (718, 700) -> painted knee crease (748, 838)..(812, 822))
    is_plum_r = (yy < 808) & ((r_s - g_s) > 10.0)
    m_thigh_r = poly_mask((H, W), [
        (686, 686), (748, 688), (808, 796), (814, 824), (748, 840),
        (702, 760), (682, 724),
    ])
    m_thigh_r[is_plum_r] = 0
    thigh_r_raw = feather_cut(src, m_thigh_r, 0.7)
    thr_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    thrd = ImageDraw.Draw(thr_bg)
    thrd.ellipse([682, 670, 750, 736], fill=(70, 72, 76, 255))
    thrd.polygon([(690, 692), (748, 690), (806, 804), (750, 826), (704, 754)], fill=(68, 70, 74, 255))
    # Forged dark-iron mechanical knee ball centered EXACTLY on KNEE_R (776, 832)!
    _draw_iron_joint_ball(thrd, KNEE_R[0], KNEE_R[1], 30.0, pin_r=6.5)
    thr_bg.alpha_composite(Image.fromarray(thigh_r_raw, 'RGBA'))
    thigh_r_im = np.array(thr_bg, dtype=np.uint8)
    save_cropped('thigh_r', thigh_r_im, meta)
    parts_saved['thigh_r'] = thigh_r_im

    # 10e. Back/Right Shin (`shin_r`: knee crease (748, 838)..(812, 822) -> ankle socket inside boot_r cuff!)
    m_shin_r = poly_mask((H, W), [
        (746, 836), (814, 820), (846, 892), (838, 906), (772, 910), (758, 860),
    ])
    shin_r_raw = feather_cut(src, m_shin_r, 0.7)
    shr_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    shrd = ImageDraw.Draw(shr_bg)
    shrd.ellipse([KNEE_R[0] - 27, KNEE_R[1] - 25, KNEE_R[0] + 27, KNEE_R[1] + 27], fill=(64, 66, 70, 255))
    shrd.polygon([(776, 892), (836, 886), (842, 936), (790, 938)], fill=(56, 58, 62, 255))
    _draw_iron_joint_ball(shrd, ANKLE_R[0], ANKLE_R[1], 25.0, pin_r=0.0)
    shr_bg.alpha_composite(Image.fromarray(shin_r_raw, 'RGBA'))
    shin_r_im = np.array(shr_bg, dtype=np.uint8)
    save_cropped('shin_r', shin_r_im, meta)
    parts_saved['shin_r'] = shin_r_im

    # 10f. Back/Right Rigid Blocky Cast-Iron Boot (`boot_r`, drawn IN FRONT of `shin_r`!)
    m_boot_r = poly_mask((H, W), [
        (766, 904), (818, 900), (858, 876), (874, 1006), (772, 1006), (766, 952),
    ])
    boot_r_raw = feather_cut(src, m_boot_r, 0.65)
    btr_bg = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    btrd = ImageDraw.Draw(btr_bg)
    btrd.polygon([(772, 906), (852, 886), (856, 916), (776, 926)], fill=(44, 44, 48, 255))
    btr_bg.alpha_composite(Image.fromarray(boot_r_raw, 'RGBA'))
    boot_r_im = np.array(btr_bg, dtype=np.uint8)
    save_cropped('boot_r', boot_r_im, meta)
    parts_saved['boot_r'] = boot_r_im

    # ------------------------------------------------------------------ 11. Ground Shadow, Additive Glows & Refined Atmospheric VFX
    shadow_im = make_ground_shadow(W, H)
    save_cropped('ground_shadow', shadow_im, meta)
    parts_saved['ground_shadow'] = shadow_im

    alarm_glow_im = make_alarm_glow(W, H)
    save_cropped('alarm_glow', alarm_glow_im, meta)
    parts_saved['alarm_glow'] = alarm_glow_im

    eyes_glow_im = make_eyes_glow(W, H)
    save_cropped('eyes_glow', eyes_glow_im, meta)
    parts_saved['eyes_glow'] = eyes_glow_im

    # 4 small delicate soft-feathered translucent steam wisps (2 per independent brass pipe!)
    steam_l1 = make_delicate_steam_wisp(W, H, PIPE_L_VENT[0], PIPE_L_VENT[1], dx_dir=-1.0, scale=0.88, variant=0)
    steam_l2 = make_delicate_steam_wisp(W, H, PIPE_L_VENT[0], PIPE_L_VENT[1], dx_dir=-1.0, scale=0.96, variant=1)
    steam_r1 = make_delicate_steam_wisp(W, H, PIPE_R_VENT[0], PIPE_R_VENT[1], dx_dir=+1.0, scale=0.92, variant=2)
    steam_r2 = make_delicate_steam_wisp(W, H, PIPE_R_VENT[0], PIPE_R_VENT[1], dx_dir=+1.0, scale=1.00, variant=3)
    for sname, sim in [('steam_l1', steam_l1), ('steam_l2', steam_l2), ('steam_r1', steam_r1), ('steam_r2', steam_r2)]:
        save_cropped(sname, sim, meta)
        parts_saved[sname] = sim

    smear_im = make_wheel_smear(W, H)
    save_cropped('wheel_smear', smear_im, meta)
    parts_saved['wheel_smear'] = smear_im

    spark_core_im = make_brake_spark_core(W, H)
    save_cropped('brake_spark_core', spark_core_im, meta)
    parts_saved['brake_spark_core'] = spark_core_im

    spark_spray_im = make_brake_spark_spray(W, H)
    save_cropped('brake_spark_spray', spark_spray_im, meta)
    parts_saved['brake_spark_spray'] = spark_spray_im

    # V9: 7 Rigid Forged-Iron Tether Chain Segments (`tether_1..tether_7`) + Incandescent `wheel_spark`!
    for k in range(7):
        tname = f'tether_{k + 1}'
        tim = make_tether_segment(W, H, variant=k)
        save_cropped(tname, tim, meta)
        parts_saved[tname] = tim

    wheel_spark_im = make_wheel_spark(W, H)
    save_cropped('wheel_spark', wheel_spark_im, meta)
    parts_saved['wheel_spark'] = wheel_spark_im

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} V9 BrakeFiend parts -> {PARTS}')

    # ------------------------------------------------------------------ Comprehensive 4x3 Visual Audit & V9 Chain-Flail Art Sheet!
    order = [
        'ground_shadow', 'pipe_l', 'pipe_r', 'coat_back',
        'thigh_l', 'shin_l', 'boot_l', 'thigh_r', 'shin_r', 'boot_r',
        'coat_l', 'coat_r', 'arm_l_upper', 'neck', 'torso', 'pauldron_l',
        'dial_housing', 'gauge_needle', 'head', 'arm_r_upper', 'pauldron_r',
        'lever_base_back', 'brake_lever', 'lever_base', 'arm_l_forearm',
        'lever_grip_cap', 'brake_wheel', 'arm_r_forearm', 'chain',
    ]
    reasm = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    for n in order:
        reasm.alpha_composite(Image.fromarray(parts_saved[n], 'RGBA'))

    tw, th = 460, 440
    sheet = Image.new('RGB', (tw * 4, th * 3), (22, 26, 34))

    def paste_tile(img_rgba: Image.Image, col: int, row: int, label: str, box=None) -> None:
        p = Image.new('RGBA', img_rgba.size, (26, 30, 40, 255))
        p.alpha_composite(img_rgba)
        cr = p.crop(box) if box else p
        thumb = Image.new('RGB', (tw, th), (26, 30, 40))
        sc = min((tw - 10) / cr.width, (th - 32) / cr.height)
        rw, rh = int(cr.width * sc), int(cr.height * sc)
        r_im = cr.resize((rw, rh), Image.LANCZOS).convert('RGB')
        thumb.paste(r_im, ((tw - rw) // 2, 28 + (th - 28 - rh) // 2))
        d = ImageDraw.Draw(thumb)
        d.rectangle([0, 0, tw, 26], fill=(14, 16, 24))
        d.text((8, 6), label, fill=(248, 224, 150))
        sheet.paste(thumb, (col * tw, row * th))

    # Row 0 Col 0: Master Source
    paste_tile(Image.fromarray(src, 'RGBA'), 0, 0, '1. V2 Master Source (1137x1142)')
    # Row 0 Col 1: 1:1 V8 Reassembled Cutouts
    paste_tile(reasm, 1, 0, '2. V8 Reassembled (Pauldrons+Dial+Rigid Legs)')

    # Row 0 Col 2: ZOOMED RIGHT ELBOW SEAM TEST AT -70, 0, +70 DEG!
    p_elb_r = Image.new('RGBA', (tw * 3, th * 3), (26, 30, 40, 255))
    sub_w = tw
    for idx_a, ang in enumerate((-70.0, 0.0, +70.0)):
        canv = Image.new('RGBA', (W, H), (26, 30, 40, 255))
        canv.alpha_composite(Image.fromarray(parts_saved['arm_r_upper'], 'RGBA'))
        # PIL rotate is CCW (positive angle = Spine CCW!)
        fore_rot = Image.fromarray(parts_saved['arm_r_forearm'], 'RGBA').rotate(ang, resample=Image.BICUBIC, center=ARM_R_EL)
        canv.alpha_composite(fore_rot)
        cr = canv.crop((770, 320, 1020, 620))
        sc = min((sub_w - 8) / cr.width, (th * 3 - 80) / cr.height)
        cr_r = cr.resize((int(cr.width * sc), int(cr.height * sc)), Image.LANCZOS)
        p_elb_r.paste(cr_r, (idx_a * sub_w + (sub_w - cr_r.width) // 2, 70))
        dd = ImageDraw.Draw(p_elb_r)
        dd.text((idx_a * sub_w + 18, 36), f'el = {ang:+.0f} deg', fill=(160, 235, 190))
    paste_tile(p_elb_r, 2, 0, '3. RIGHT ELBOW SEAM AUDIT (-70 / 0 / +70 deg)')

    # Row 0 Col 3: LEFT ELBOW (-60/0/+60) & RIGID KNEE BEND AUDIT (0 & +45 deg)!
    p_jk = Image.new('RGBA', (tw * 2, th * 2), (26, 30, 40, 255))
    # Top row: Left elbow at -55 and +55
    for idx_a, ang in enumerate((-55.0, +55.0)):
        canv = Image.new('RGBA', (W, H), (26, 30, 40, 255))
        canv.alpha_composite(Image.fromarray(parts_saved['arm_l_upper'], 'RGBA'))
        fore_rot = Image.fromarray(parts_saved['arm_l_forearm'], 'RGBA').rotate(ang, resample=Image.BICUBIC, center=ARM_L_EL)
        canv.alpha_composite(fore_rot)
        cr = canv.crop((140, 390, 500, 660)).resize((tw - 10, th - 40), Image.LANCZOS)
        p_jk.paste(cr, (idx_a * tw + 5, 36))
    # Bottom row: Rigid leg_l & leg_r knees bent +45 deg!
    canv_kl = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    canv_kl.alpha_composite(Image.fromarray(parts_saved['thigh_l'], 'RGBA'))
    shl_rot = Image.fromarray(parts_saved['shin_l'], 'RGBA').rotate(42.0, resample=Image.BICUBIC, center=KNEE_L)
    canv_kl.alpha_composite(shl_rot)
    cr_kl = canv_kl.crop((420, 680, 680, 960)).resize((tw - 20, th - 20), Image.LANCZOS)
    p_jk.paste(cr_kl, (10, th + 10))
    canv_kr = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    canv_kr.alpha_composite(Image.fromarray(parts_saved['thigh_r'], 'RGBA'))
    shr_rot = Image.fromarray(parts_saved['shin_r'], 'RGBA').rotate(42.0, resample=Image.BICUBIC, center=KNEE_R)
    canv_kr.alpha_composite(shr_rot)
    cr_kr = canv_kr.crop((660, 680, 920, 960)).resize((tw - 20, th - 20), Image.LANCZOS)
    p_jk.paste(cr_kr, (tw + 10, th + 10))
    paste_tile(p_jk, 3, 0, '4. L-Elbow (-55/+55) & Rigid Knees (+42 deg)')

    # Row 1 Col 0: Torso Backing (Dial & Pauldrons Removed!) + Spotless Dial Housing!
    p_td = Image.new('RGBA', (tw * 2, th * 2), (26, 30, 40, 255))
    t_cr = Image.fromarray(parts_saved['torso'], 'RGBA').crop((450, 270, 810, 760)).resize((tw - 10, th * 2 - 40), Image.LANCZOS)
    p_td.paste(t_cr, (5, 20), t_cr)
    d_cr = Image.fromarray(parts_saved['dial_housing'], 'RGBA').crop((500, 420, 710, 630)).resize((tw - 20, tw - 20), Image.LANCZOS)
    p_td.paste(d_cr, (tw + 10, 20), d_cr)
    pl_cr = Image.fromarray(parts_saved['pauldron_l'], 'RGBA').crop((425, 345, 495, 485)).resize((120, 240), Image.LANCZOS)
    pr_cr = Image.fromarray(parts_saved['pauldron_r'], 'RGBA').crop((710, 280, 840, 455)).resize((180, 240), Image.LANCZOS)
    p_td.paste(pl_cr, (tw + 20, th + 60), pl_cr)
    p_td.paste(pr_cr, (tw + 165, th + 60), pr_cr)
    paste_tile(p_td, 0, 1, '5. Torso Iron Backing + Spotless Dial + Pauldrons')

    # Row 1 Col 1: Refined Atmospheric VFX Preview (4 wisps @ 0.52 alpha, sleek wheel_smear @ 0.62, 2-layer sparks!)
    vfx_prev = Image.new('RGBA', (W, H), (22, 24, 32, 255))
    for sname, alpha_m, ox_s, oy_s in [
        ('steam_l1', 0.52, -16, -24), ('steam_l2', 0.44, -6, -6),
        ('steam_r1', 0.52, +18, -28), ('steam_r2', 0.44, +8, -8),
    ]:
        arr_s = parts_saved[sname].copy()
        arr_s[..., 3] = np.clip(arr_s[..., 3].astype(np.float32) * alpha_m, 0, 255).astype(np.uint8)
        im_s = Image.fromarray(arr_s, 'RGBA')
        tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
        tmp.paste(im_s, (ox_s, oy_s))
        vfx_prev.alpha_composite(tmp)
    for n in order:
        if n == 'gauge_needle':
            vfx_prev.alpha_composite(Image.fromarray(parts_saved[n], 'RGBA').rotate(-124, resample=Image.BICUBIC, center=DIAL_HUB))
        else:
            vfx_prev.alpha_composite(Image.fromarray(parts_saved[n], 'RGBA'))
    vfx_prev.alpha_composite(Image.fromarray(eyes_glow_im, 'RGBA'))
    vfx_prev.alpha_composite(Image.fromarray(alarm_glow_im, 'RGBA'))
    vfx_prev.alpha_composite(Image.fromarray(spark_spray_im, 'RGBA'))
    vfx_prev.alpha_composite(Image.fromarray(spark_core_im, 'RGBA'))
    # Show sleek wheel_smear cleanly out in front on the left (`x ~ 160..360`)
    sm_arr = smear_im.copy()
    sm_arr[..., 3] = np.clip(sm_arr[..., 3].astype(np.float32) * 0.64, 0, 255).astype(np.uint8)
    sm_tmp = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    sm_tmp.paste(Image.fromarray(sm_arr, 'RGBA'), (-140, 120))
    vfx_prev.alpha_composite(sm_tmp)
    paste_tile(vfx_prev, 1, 1, '6. Refined VFX (4 Soft Wisps + Smear + 2-Layer Sparks)')

    # Row 1 Col 2: Split Pipes + 3-Panel Coat Separation
    p_pc = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    # Shift pipe_l left-up slightly and pipe_r right-up slightly to prove clean separation!
    tmp_pl = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tmp_pl.paste(Image.fromarray(parts_saved['pipe_l'], 'RGBA'), (-24, -10))
    tmp_pr = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tmp_pr.paste(Image.fromarray(parts_saved['pipe_r'], 'RGBA'), (+24, -10))
    p_pc.alpha_composite(tmp_pl)
    p_pc.alpha_composite(tmp_pr)
    p_pc.alpha_composite(Image.fromarray(parts_saved['coat_back'], 'RGBA'))
    tmp_cl = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tmp_cl.paste(Image.fromarray(parts_saved['coat_l'], 'RGBA'), (-35, 0))
    tmp_cr = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    tmp_cr.paste(Image.fromarray(parts_saved['coat_r'], 'RGBA'), (+35, 0))
    p_pc.alpha_composite(tmp_cl)
    p_pc.alpha_composite(tmp_cr)
    paste_tile(p_pc, 2, 1, '7. Independent Pipes + 3-Panel Coat Split', box=(460, 160, 900, 830))

    # Row 1 Col 3: Floor Quadrant Hinge (0 & -43 deg) + 2-Layer Sparks
    p_lv = Image.new('RGBA', (W, H), (26, 30, 40, 255))
    p_lv.alpha_composite(Image.fromarray(parts_saved['lever_base_back'], 'RGBA'))
    p_lv.alpha_composite(Image.fromarray(parts_saved['brake_lever'], 'RGBA'))
    p_lv.alpha_composite(Image.fromarray(parts_saved['brake_lever'], 'RGBA').rotate(-43, resample=Image.BICUBIC, center=LEVER_PIVOT))
    p_lv.alpha_composite(Image.fromarray(parts_saved['lever_base'], 'RGBA'))
    p_lv.alpha_composite(Image.fromarray(spark_spray_im, 'RGBA'))
    p_lv.alpha_composite(Image.fromarray(spark_core_im, 'RGBA'))
    paste_tile(p_lv, 3, 1, '8. Floor Quadrant (0/-43 deg) + 2-Layer Sparks', box=(80, 500, 560, 1020))

    # Row 2 Col 0: V9 Seamless 6-Spoke Brake Wheel (0 deg vs 180 deg spin audit!)
    p_wh = Image.new('RGBA', (tw * 2, th * 2), (26, 30, 40, 255))
    wh_pil = Image.fromarray(wheel_circ, 'RGBA')
    wh_0 = wh_pil.crop((int(whx - 105), int(why - 105), int(whx + 105), int(why + 105))).resize((400, 400), Image.LANCZOS)
    wh_180 = wh_pil.rotate(180.0, resample=Image.BICUBIC, center=(whx, why)).crop(
        (int(whx - 105), int(why - 105), int(whx + 105), int(why + 105))
    ).resize((400, 400), Image.LANCZOS)
    p_wh.paste(wh_0, (30, 230), wh_0)
    p_wh.paste(wh_180, (tw + 30, 230), wh_180)
    dd_w = ImageDraw.Draw(p_wh)
    dd_w.text((150, 170), '0 deg (Rest)', fill=(170, 238, 195))
    dd_w.text((tw + 130, 170), '180 deg (Spun)', fill=(170, 238, 195))
    paste_tile(p_wh, 0, 2, '9. V9 Seamless 6-Spoke Cast-Iron Wheel (0° / 180°)')

    # Row 2 Col 1: V9 Interlocking Forged Tether Chain (Straight 3-Link + Curved 30 deg Whip Test!)
    p_tc = Image.new('RGBA', (540, 420), (26, 30, 40, 255))
    # Top row: 3 straight consecutive links (`tether_1..3`) at +112px step!
    for k in range(3):
        t_im = Image.fromarray(parts_saved[f'tether_{k + 1}'], 'RGBA').crop((420, 590, 580, 650))
        p_tc.alpha_composite(t_im, (42 + k * 112, 84))
    # Bottom row: 3 curved links bending +22 deg per joint around exact pivot!
    cx_b, cy_b, ang_b = 76.0, 290.0, -24.0
    for k in range(3):
        full_t = Image.fromarray(parts_saved[f'tether_{k + 4}'], 'RGBA')
        # Shift so TETHER_PIVOT lands on (cx_b, cy_b), then rotate CCW (note PIL rotate is CCW on screen Y-down = -ang_b!)
        rot_t = full_t.rotate(-ang_b, resample=Image.BICUBIC, center=TETHER_PIVOT)
        # Paste into p_tc using offset
        ox_p = int(round(cx_b - TETHER_PIVOT[0]))
        oy_p = int(round(cy_b - TETHER_PIVOT[1]))
        tmp_c = Image.new('RGBA', p_tc.size, (0, 0, 0, 0))
        tmp_c.paste(rot_t, (ox_p, oy_p))
        p_tc.alpha_composite(tmp_c)
        cx_b += TETHER_LEN * math.cos(math.radians(ang_b))
        cy_b += TETHER_LEN * math.sin(math.radians(ang_b))
        ang_b += 24.0
    dd_t = ImageDraw.Draw(p_tc)
    dd_t.text((24, 42), 'Straight 3-Link Interlock (112px step, hollow links!)', fill=(170, 238, 195))
    dd_t.text((24, 210), 'Curved 24 deg/Joint Whip Bend Interlock Audit:', fill=(170, 238, 195))
    paste_tile(p_tc, 1, 2, '10. V9 Forged Tether Chain (Straight + 24° Bend)')

    # Row 2 Col 2: V9 Incandescent Wheel Impact Spark (`wheel_spark`)
    sp_cr = Image.fromarray(wheel_spark_im, 'RGBA').crop((325, 475, 535, 685))
    paste_tile(sp_cr, 2, 2, '11. V9 Incandescent Wheel Impact Spark (wheel_spark)')

    # Row 2 Col 3: V9 Full Chain-Flail Assembly Preview (Clenched Gauntlet -> Chain -> Wheel -> Spark)
    p_asm = Image.new('RGBA', (620, 380), (24, 28, 38, 255))
    # Draw 3 links leading right-to-left from gauntlet at (510, 195) to wheel hub at (174, 195)!
    for k in range(3):
        full_t = Image.fromarray(parts_saved[f'tether_{k + 1}'], 'RGBA')
        rot_t = full_t.rotate(180.0, resample=Image.BICUBIC, center=TETHER_PIVOT)
        sx_t = 510 - k * 112
        tmp_c = Image.new('RGBA', p_asm.size, (0, 0, 0, 0))
        tmp_c.paste(rot_t, (int(round(sx_t - TETHER_PIVOT[0])), int(round(195 - TETHER_PIVOT[1]))))
        p_asm.alpha_composite(tmp_c)
    # Place seamless wheel centered on (174, 195) IN FRONT of chain!
    wh_asm = Image.fromarray(wheel_circ, 'RGBA').crop((int(whx - 102), int(why - 102), int(whx + 102), int(why + 102)))
    p_asm.alpha_composite(wh_asm, (174 - 102, 195 - 102))
    # Place right iron gauntlet on (510, 195) IN FRONT of chain!
    gf_cr = Image.fromarray(parts_saved['arm_r_forearm'], 'RGBA').crop((840, 480, 995, 670))
    p_asm.alpha_composite(gf_cr, (510 - (914 - 840), 195 - (644 - 480)))
    # Composite additive wheel_spark on leading edge of wheel (110, 195)!
    sp_a = np.array(p_asm, dtype=np.float32)
    sp_ov = np.zeros_like(sp_a)
    sp_patch = np.array(sp_cr, dtype=np.float32)
    x_s0, y_s0 = 110 - sp_patch.shape[1] // 2, 195 - sp_patch.shape[0] // 2
    sp_ov[max(0, y_s0):y_s0 + sp_patch.shape[0], max(0, x_s0):x_s0 + sp_patch.shape[1]] = sp_patch[
        max(0, -y_s0):, max(0, -x_s0):
    ]
    aa = sp_ov[..., 3:4] / 255.0
    sp_a[..., :3] = np.clip(sp_a[..., :3] + sp_ov[..., :3] * aa, 0.0, 255.0)
    p_asm = Image.fromarray(sp_a.astype(np.uint8), 'RGBA')
    paste_tile(p_asm, 3, 2, '12. V9 Assembly: Gauntlet -> Chain -> Wheel -> Spark')

    sheet.save(PREVIEW_LOCAL)
    print(f'Saved V9 parts & seam audit preview -> {PREVIEW_LOCAL}')


if __name__ == '__main__':
    main()
