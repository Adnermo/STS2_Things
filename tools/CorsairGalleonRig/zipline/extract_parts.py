"""Extract clean segmented parts + inpainted backgrounds + un-foreshortened circular 6-spoke brass
pulley + lineless Mega Crit matte-gouache VFX for corsair_zipline (滑索锚座).

Works at native 718x866 source precision, then saves crisp 0.50x supersampled RGBA PNGs (~3.3x
denser than the 106x128 Godot 1:1 display size) so the full atlas packs tightly into <= 1024x1024 POT.
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_anchor_rgba.png'
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

# Downscale saved PNGs by 0.50x of source (718x866 -> ~359x433 = 3.30x supersampled over 106x128!)
TEX_SCALE = 0.50

# Exact fitted front pulley wheel 2.5D elliptical plane (source canvas coords)
PULLEY_C = (481.5, 369.0)
PULLEY_PLANE = (0.54, 0.734, 1.0, 0.0, 0.0)  # (rot_spine_deg, scaleX, scaleY, shx, shy)


def _plane_mat_img(center: tuple[float, float], plane: tuple[float, float, float, float, float]) -> np.ndarray:
    rot, sx, sy, shx, shy = plane
    ax = math.radians(rot + shx)
    ay = math.radians(rot + 90.0 + shy)
    a, b = math.cos(ax) * sx, math.cos(ay) * sy
    c, d = math.sin(ax) * sx, math.sin(ay) * sy
    cx, cy = center
    A = np.array([[a, -b], [-c, d]], dtype=np.float64)
    t = np.array([cx, cy], dtype=np.float64) - A @ np.array([cx, cy], dtype=np.float64)
    return np.array([[A[0, 0], A[0, 1], t[0]], [A[1, 0], A[1, 1], t[1]]], dtype=np.float64)


def _inv_affine(M: np.ndarray) -> np.ndarray:
    A = M[:, :2]
    t = M[:, 2]
    Ai = np.linalg.inv(A)
    ti = -Ai @ t
    return np.array([[Ai[0, 0], Ai[0, 1], ti[0]], [Ai[1, 0], Ai[1, 1], ti[1]]], dtype=np.float64)


def defringe_white(rgba: np.ndarray, lum_thresh: float = 195.0, chroma_max: float = 34.0) -> np.ndarray:
    """Remove subtle 1-2px bright JPEG cutout halos on outer silhouettes without touching warm highlights."""
    out = rgba.astype(np.float32).copy()
    al = out[..., 3]
    solid = al > 16
    bg = (~solid).astype(np.uint8)
    r1 = (cv2.dilate(bg, np.ones((3, 3), np.uint8)) > 0) & solid
    r2 = (cv2.dilate(r1.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & solid & (~r1)
    interior = solid & (~r1) & (~r2)
    h, w = al.shape
    for ring, strength in ((r1, 1.0), (r2, 0.55)):
        ys, xs = np.where(ring)
        for y, x in zip(ys, xs):
            p = out[y, x, :3]
            lum = float(p.mean())
            ch = float(p.max() - p.min())
            if lum > lum_thresh and ch < chroma_max:
                y0, y1 = max(0, y - 3), min(h, y + 4)
                x0, x1 = max(0, x - 3), min(w, x + 4)
                sm = interior[y0:y1, x0:x1]
                if sm.any():
                    fg = out[y0:y1, x0:x1, :3][sm].mean(axis=0)
                    out[y, x, :3] = p * (1.0 - strength) + fg * strength
                    if ring is r1 and lum > 228 and ch < 20:
                        out[y, x, 3] *= max(0.25, (252.0 - lum) / 28.0)
    out[out[..., 3] < 3, :4] = 0
    return np.clip(out, 0, 255).astype(np.uint8)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]], feather: float = 0.0) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    arr = np.round(np.array(pts, dtype=np.float32)).astype(np.int32)
    cv2.fillPoly(m, [arr], 255)
    f = m.astype(np.float32) / 255.0
    if feather > 0.0:
        f = cv2.GaussianBlur(f, (0, 0), feather)
    return f


def inpaint_rgba(img_rgba: np.ndarray, mask_bool: np.ndarray, radius: int = 10) -> None:
    m8 = (mask_bool & (img_rgba[..., 3] > 20)).astype(np.uint8) * 255
    if not m8.any():
        return
    bgr = cv2.cvtColor(img_rgba[..., :3], cv2.COLOR_RGB2BGR)
    out = cv2.inpaint(bgr, m8, radius, cv2.INPAINT_TELEA)
    rgb = cv2.cvtColor(out, cv2.COLOR_BGR2RGB)
    sel = m8 > 0
    img_rgba[sel, :3] = rgb[sel]


def save_part(
    meta: dict,
    name: str,
    rgba: np.ndarray,
    origin_xy: tuple[float, float] = (0.0, 0.0),
    pad: int = 3,
    tex_scale: float = TEX_SCALE,
) -> None:
    """Save tight straight-alpha supersampled RGBA PNG & record exact source-canvas bbox."""
    a = rgba[..., 3]
    ys, xs = np.where(a > 2)
    assert len(xs) > 0, f'Part {name} is completely empty!'
    h, w = rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + pad + 1)
    y1 = min(h, int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1].copy()
    crop[crop[..., 3] == 0, :3] = 0
    sw, sh = x1 - x0, y1 - y0

    # Resize cleanly using premultiplied alpha to avoid dark halos
    pw = max(4, int(round(sw * tex_scale)))
    ph = max(4, int(round(sh * tex_scale)))
    if (pw, ph) != (sw, sh):
        cf = crop.astype(np.float32)
        aa = cf[..., 3:4] / 255.0
        pm = np.dstack([cf[..., :3] * aa, cf[..., 3:4]])
        pm_r = cv2.resize(pm, (pw, ph), interpolation=cv2.INTER_AREA)
        ar = pm_r[..., 3:4] / 255.0
        rgb_r = np.where(ar > 1e-4, pm_r[..., :3] / np.maximum(ar, 1e-4), 0.0)
        out = np.dstack([np.clip(rgb_r, 0, 255), np.clip(pm_r[..., 3:4], 0, 255)]).astype(np.uint8)
        out[out[..., 3] <= 2, :] = 0
    else:
        out = crop

    Image.fromarray(out, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    meta[name] = {
        'x': round(float(origin_xy[0] + x0), 3),
        'y': round(float(origin_xy[1] + y0), 3),
        'w': round(float(sw), 3),
        'h': round(float(sh), 3),
        'pw': int(pw),
        'ph': int(ph),
    }


def save_full_box(
    meta: dict,
    name: str,
    rgba: np.ndarray,
    x0: float,
    y0: float,
    tex_scale: float = TEX_SCALE,
) -> None:
    crop = rgba.copy()
    crop[crop[..., 3] == 0, :3] = 0
    sh, sw = crop.shape[:2]
    pw = max(4, int(round(sw * tex_scale)))
    ph = max(4, int(round(sh * tex_scale)))
    if (pw, ph) != (sw, sh):
        cf = crop.astype(np.float32)
        aa = cf[..., 3:4] / 255.0
        pm = np.dstack([cf[..., :3] * aa, cf[..., 3:4]])
        pm_r = cv2.resize(pm, (pw, ph), interpolation=cv2.INTER_AREA)
        ar = pm_r[..., 3:4] / 255.0
        rgb_r = np.where(ar > 1e-4, pm_r[..., :3] / np.maximum(ar, 1e-4), 0.0)
        out = np.dstack([np.clip(rgb_r, 0, 255), np.clip(pm_r[..., 3:4], 0, 255)]).astype(np.uint8)
        out[out[..., 3] <= 2, :] = 0
    else:
        out = crop
    Image.fromarray(out, 'RGBA').save(PARTS / f'{name}.png', optimize=True)
    meta[name] = {
        'x': round(float(x0), 3),
        'y': round(float(y0), 3),
        'w': round(float(sw), 3),
        'h': round(float(sh), 3),
        'pw': int(pw),
        'ph': int(ph),
    }


def extract_unfocussed_circular(
    src_rgba: np.ndarray,
    part_mask: np.ndarray,
    center: tuple[float, float],
    plane: tuple[float, float, float, float, float],
    half_size: int,
) -> tuple[np.ndarray, tuple[float, float]]:
    isolated = src_rgba.copy()
    isolated[..., 3] = np.clip(isolated[..., 3].astype(np.float32) * part_mask, 0, 255).astype(np.uint8)
    rgb = isolated[..., :3].astype(np.float32)
    al = isolated[..., 3].astype(np.float32)
    known = al > 12
    for _ in range(4):
        kd = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        sm = cv2.blur(rgb * known[..., None], (3, 3))
        ct = cv2.blur(known.astype(np.float32), (3, 3))
        new = kd & (~known)
        rgb[new] = sm[new] / np.maximum(ct[new, None], 1e-6)
        known = kd

    M_fwd = _plane_mat_img(center, plane)
    M_inv = _inv_affine(M_fwd)
    cx, cy = center
    x0 = cx - half_size
    y0 = cy - half_size
    size = half_size * 2
    M_shift = M_inv.copy()
    M_shift[0, 2] -= x0
    M_shift[1, 2] -= y0

    w_rgb = cv2.warpAffine(rgb, M_shift, (size, size), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)
    w_al = cv2.warpAffine(al, M_shift, (size, size), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_CONSTANT, borderValue=0.0)
    out = np.dstack([np.clip(w_rgb, 0, 255), np.clip(w_al, 0, 255)]).astype(np.uint8)
    out[out[..., 3] < 4, :] = 0
    return out, (x0, y0)


def main() -> None:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    H, W = raw.shape[:2]
    assert (W, H) == (718, 866), f'Unexpected size: {(W, H)}'

    # Remove the 2 small enclosed pure-white background specks inside the brass pulley wheel
    yy, xx = np.mgrid[0:H, 0:W]
    r_f, g_f, b_f, a_f = [raw[..., k].astype(np.float32) for k in range(4)]
    chroma = np.max(raw[..., :3], axis=2).astype(np.float32) - np.min(raw[..., :3], axis=2).astype(np.float32)
    speck_box = (xx >= 500) & (xx <= 532) & (yy >= 282) & (yy <= 452)
    white_specks = speck_box & (r_f > 210) & (g_f > 210) & (b_f > 205) & (chroma < 26)
    white_specks = cv2.dilate(white_specks.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    clean = raw.copy()
    clean[white_specks] = (0, 0, 0, 0)
    clean = defringe_white(clean, lum_thresh=192.0, chroma_max=34.0)

    # Refresh channels
    meta: dict = {}

    # ── 1. Ground Shadow (subtle flat gouache oval under all 4 anchor claws) ───────────────
    sh_w, sh_h = 680, 170
    sh_im = Image.new('RGBA', (sh_w, sh_h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh_im, 'RGBA')
    sd.ellipse([26, 22, sh_w - 26, sh_h - 22], fill=(20, 26, 36, 72))
    sd.ellipse([96, 42, sh_w - 96, sh_h - 38], fill=(16, 22, 32, 82))
    save_full_box(meta, 'ground_shadow', np.array(sh_im), 358.5 - sh_w / 2, 796.0 - sh_h / 2, tex_scale=0.32)

    # ── 2. Top Brass Eye-Ring (`eye_ring`) ─────────────────────────────────────────────────
    eye_poly = [
        (300, 2), (452, 2), (452, 134), (408, 152),
        (398, 158), (344, 158), (336, 152), (300, 128),
    ]
    m_eye = poly_mask((H, W), eye_poly, feather=0.6)
    # Trim verdigris pixels right along the bottom collar edge (y 142..162)
    rc, gc, bc, ac = [clean[..., k].astype(np.float32) for k in range(4)]
    is_verdigris = (gc > rc - 6) & (bc > 80) & ((rc - bc) < 34)
    collar_zone = (yy >= 134) & (yy <= 165)
    m_eye[collar_zone & is_verdigris] = 0.0
    m_eye = cv2.GaussianBlur(m_eye, (3, 3), 0.35)
    eye_rgba = clean.copy()
    eye_rgba[..., 3] = np.clip(ac * m_eye, 0, 255).astype(np.uint8)
    # Add tiny dark bronze seat plug at bottom of collar so slight tilts show zero gap
    ed = Image.fromarray(eye_rgba, 'RGBA')
    edd = ImageDraw.Draw(ed, 'RGBA')
    edd.ellipse([348, 149, 395, 161], fill=(116, 86, 52, 240))
    eye_arr = np.array(ed, dtype=np.uint8)
    # Keep original painted collar crisp on top & drop tiny isolated stray specks
    orig_top = eye_rgba[..., 3:4].astype(np.float32) / 255.0
    eye_arr[..., :3] = np.clip(eye_arr[..., :3] * (1 - orig_top) + eye_rgba[..., :3] * orig_top, 0, 255).astype(np.uint8)
    eye_arr[..., 3] = np.maximum(eye_arr[..., 3], eye_rgba[..., 3])
    nc, lc, stc, _ = cv2.connectedComponentsWithStats((eye_arr[..., 3] > 24).astype(np.uint8))
    if nc > 1:
        best = 1 + int(np.argmax(stc[1:, cv2.CC_STAT_AREA]))
        keep_cc = cv2.dilate((lc == best).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        eye_arr[~keep_cc] = 0
    save_part(meta, 'eye_ring', eye_arr)

    # ── 3. Top-Left Signal Bulb (`signal_bulb`) + Lineless Gouache Halo (`signal_glow`) ────
    bulb_poly = [
        (216, 94), (275, 92), (308, 146), (298, 156), (252, 188), (242, 180), (214, 134),
    ]
    m_bulb = poly_mask((H, W), bulb_poly, feather=0.5)
    # Exclude verdigris top bevel below the dark charcoal bezel
    bezel_zone = (yy >= 142) & (yy <= 194)
    m_bulb[bezel_zone & is_verdigris] = 0.0
    m_bulb = cv2.GaussianBlur(m_bulb, (3, 3), 0.3)
    bulb_rgba = clean.copy()
    bulb_rgba[..., 3] = np.clip(ac * m_bulb, 0, 255).astype(np.uint8)
    nc, lc, stc, _ = cv2.connectedComponentsWithStats((bulb_rgba[..., 3] > 28).astype(np.uint8))
    if nc > 1:
        best = 1 + int(np.argmax(stc[1:, cv2.CC_STAT_AREA]))
        keep_cc = cv2.dilate((lc == best).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        bulb_rgba[~keep_cc] = 0
    save_part(meta, 'signal_bulb', bulb_rgba)

    # V3 Subtle warm lantern glass aura (NO giant spiky clipart star sticker!)
    gw, gh = 128, 128
    gcx, gcy = gw / 2.0, gh / 2.0
    gy, gx = np.mgrid[0:gh, 0:gw]
    gr = np.hypot((gx - gcx) / 44.0, (gy - gcy) / 48.0)
    # Soft warm amber atmospheric lantern halo hugging the lamp glass dome
    a_outer = np.clip(1.0 - gr, 0.0, 1.0) ** 2.1 * 92.0
    a_core = np.clip(1.0 - gr / 0.52, 0.0, 1.0) ** 1.6 * 76.0
    gl_a = np.clip(a_outer + a_core, 0.0, 138.0)
    core_w = np.clip(1.0 - gr / 0.58, 0.0, 1.0)
    gl_arr = np.zeros((gh, gw, 4), dtype=np.uint8)
    gl_arr[..., 0] = 255
    gl_arr[..., 1] = np.clip(174.0 + 54.0 * core_w, 0, 255).astype(np.uint8)
    gl_arr[..., 2] = np.clip(54.0 + 102.0 * core_w, 0, 255).astype(np.uint8)
    gl_arr[..., 3] = gl_a.astype(np.uint8)
    gl_arr[gl_arr[..., 3] < 3, :] = 0
    save_full_box(meta, 'signal_glow', gl_arr, 258.0 - gcx, 134.0 - gcy, tex_scale=0.50)

    # ── 4. Four Dark Slate Anchor Claws (2 back behind pedestal, 2 front bolted on!) ───────
    # claw_back_l (tucked cleanly under pedestal left edge x~188..218)
    cbl_poly = [
        (0, 460), (206, 462), (192, 568), (112, 668), (104, 795), (0, 795),
    ]
    m_cbl = poly_mask((H, W), cbl_poly, feather=0.4)
    # Exclude verdigris pedestal left edge (x > 176 with greenish/tan color)
    is_ped_edge = (xx >= 175) & ((gc > 85) | ((rc - bc) > 20))
    m_cbl[is_ped_edge] = 0.0
    cbl_rgba = clean.copy()
    cbl_rgba[..., 3] = np.clip(ac * m_cbl, 0, 255).astype(np.uint8)
    # Extend dark slate shoulder +32px rightward behind pedestal so leaning never shows gap
    cbld = Image.fromarray(cbl_rgba, 'RGBA')
    cdraw = ImageDraw.Draw(cbld, 'RGBA')
    cdraw.polygon([(176, 476), (222, 466), (218, 548), (170, 560)], fill=(54, 60, 68, 255))
    cdraw.polygon([(178, 476), (222, 466), (220, 492), (176, 502)], fill=(76, 82, 92, 255))
    cbl_out = np.array(cbld, dtype=np.uint8)
    orig_cbl = cbl_rgba[..., 3:4].astype(np.float32) / 255.0
    cbl_out[..., :3] = np.clip(cbl_out[..., :3] * (1 - orig_cbl) + cbl_rgba[..., :3] * orig_cbl, 0, 255).astype(np.uint8)
    cbl_out[..., 3] = np.maximum(cbl_out[..., 3], cbl_rgba[..., 3])
    save_part(meta, 'claw_back_l', cbl_out)

    # claw_back_r (rear right claw hanging behind pedestal bottom, x=430..548, y=566..765)
    cbr_poly = [
        (430, 560), (528, 560), (552, 678), (525, 768), (428, 768), (432, 650),
    ]
    m_cbr = poly_mask((H, W), cbr_poly, feather=0.4)
    # Exclude pedestal bottom brown-green edge (y < 586 where brownish-green)
    m_cbr[(yy < 588) & ((rc - bc) > 12)] = 0.0
    # Exclude claw_front_r overlap on upper right (x > 470, y < 580)
    cbr_rgba = clean.copy()
    cbr_rgba[..., 3] = np.clip(ac * m_cbr, 0, 255).astype(np.uint8)
    cbrd = Image.fromarray(cbr_rgba, 'RGBA')
    cdraw_r = ImageDraw.Draw(cbrd, 'RGBA')
    cdraw_r.polygon([(442, 540), (506, 540), (510, 594), (442, 594)], fill=(34, 38, 44, 255))
    cbr_out = np.array(cbrd, dtype=np.uint8)
    orig_cbr = cbr_rgba[..., 3:4].astype(np.float32) / 255.0
    cbr_out[..., :3] = np.clip(cbr_out[..., :3] * (1 - orig_cbr) + cbr_rgba[..., :3] * orig_cbr, 0, 255).astype(np.uint8)
    cbr_out[..., 3] = np.maximum(cbr_out[..., 3], cbr_rgba[..., 3])
    # Clean stray hair specks on claw_back_r
    cbr_er = cv2.morphologyEx((cbr_out[..., 3] > 32).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    nc, lc, stc, _ = cv2.connectedComponentsWithStats(cbr_er)
    if nc > 1:
        best = 1 + int(np.argmax(stc[1:, cv2.CC_STAT_AREA]))
        keep_cc = cv2.dilate((lc == best).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
        cbr_out[~keep_cc] = 0
    save_part(meta, 'claw_back_r', cbr_out)

    # claw_front_l (foreground left bolted claw, exact chamfered socket top at y~502)
    cfl_poly = [
        (244, 500), (340, 502), (338, 586), (294, 622), (242, 725),
        (274, 756), (208, 862), (192, 862), (146, 762), (168, 742),
        (170, 646), (196, 566), (218, 530),
    ]
    m_cfl = poly_mask((H, W), cfl_poly, feather=0.45)
    # Trim any green/brown pedestal sliver right along socket seam
    is_slate_dark = ((rc - bc) < 12) & ((gc - bc) < 12) & (rc < 128)
    seam_cfl = (yy >= 494) & (yy <= 592) & (xx >= 190) & (xx <= 346)
    m_cfl[seam_cfl & (~is_slate_dark)] = 0.0
    cfl_u8 = (m_cfl > 0.35).astype(np.uint8)
    # Keep largest component
    nc, lc, sc_st, _ = cv2.connectedComponentsWithStats(cfl_u8)
    if nc > 1:
        best = 1 + int(np.argmax(sc_st[1:, cv2.CC_STAT_AREA]))
        cfl_u8 = (lc == best).astype(np.uint8)
    cfl_m = cv2.GaussianBlur(cfl_u8.astype(np.float32), (3, 3), 0.35)
    cfl_rgba = clean.copy()
    cfl_rgba[..., 3] = np.clip(ac * cfl_m, 0, 255).astype(np.uint8)
    save_part(meta, 'claw_front_l', cfl_rgba)

    # claw_front_r (foreground right bolted claw, exact socket at x=471..540, y=492..575)
    cfr_poly = [
        (470, 494), (534, 488), (602, 514), (664, 568), (714, 668),
        (714, 822), (680, 832), (620, 724), (648, 704), (598, 636),
        (536, 594), (474, 570),
    ]
    m_cfr = poly_mask((H, W), cfr_poly, feather=0.45)
    seam_cfr = (yy >= 484) & (yy <= 578) & (xx >= 464) & (xx <= 548)
    m_cfr[seam_cfr & (~is_slate_dark)] = 0.0
    cfr_u8 = (m_cfr > 0.35).astype(np.uint8)
    nc, lc, sc_st, _ = cv2.connectedComponentsWithStats(cfr_u8)
    if nc > 1:
        best = 1 + int(np.argmax(sc_st[1:, cv2.CC_STAT_AREA]))
        cfr_u8 = (lc == best).astype(np.uint8)
    cfr_m = cv2.GaussianBlur(cfr_u8.astype(np.float32), (3, 3), 0.35)
    cfr_rgba = clean.copy()
    cfr_rgba[..., 3] = np.clip(ac * cfr_m, 0, 255).astype(np.uint8)
    save_part(meta, 'claw_front_r', cfr_rgba)

    # ── 5. Pulley Assembly: spool_drum + spool_rope_bands + pulley_spokes + pulley_rim_outer ─
    cx, cy = PULLEY_C
    # Evaluate elliptical radial coords in exact pulley plane
    M_inv_p = _inv_affine(_plane_mat_img(PULLEY_C, PULLEY_PLANE))
    ux = M_inv_p[0, 0] * xx + M_inv_p[0, 1] * yy + M_inv_p[0, 2] - cx
    uy = M_inv_p[1, 0] * xx + M_inv_p[1, 1] * yy + M_inv_p[1, 2] - cy
    r_ell = np.hypot(ux, uy)  # exact un-foreshortened circular radius! (outer face ~100.5, inner hole ~84.5)

    # Outer extruded back wall of front wheel flange (shifted +20px to the right!)
    ux_r = M_inv_p[0, 0] * (xx - 20.5) + M_inv_p[0, 1] * (yy - 0.5) + M_inv_p[0, 2] - cx
    uy_r = M_inv_p[1, 0] * (xx - 20.5) + M_inv_p[1, 1] * (yy - 0.5) + M_inv_p[1, 2] - cy
    r_ell_r = np.hypot(ux_r, uy_r)

    # 5a. `spool_drum`: rear brass flange + hemp rope cylinder (extending cleanly behind right spokes, zero rim whiskers!)
    spool_box = (xx >= 530) & (xx <= 702) & (yy >= 274) & (yy <= 452)
    spool_vis = spool_box & (r_ell_r > 103.5) & (r_ell > 104.0) & (yy >= 292) & (yy <= 438)
    # Also include the rear right brass flange full vertical span (x >= 596)
    spool_vis |= (xx >= 596) & (xx <= 702) & (yy >= 274) & (yy <= 452) & (ac > 20)
    spool_rgba = np.zeros_like(clean)
    spool_rgba[spool_vis] = clean[spool_vis]
    # Remove any thin isolated rim whisker fragments
    sv_open = cv2.morphologyEx((spool_rgba[..., 3] > 24).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    nc, lc, stc, _ = cv2.connectedComponentsWithStats(sv_open)
    if nc > 1:
        best = 1 + int(np.argmax(stc[1:, cv2.CC_STAT_AREA]))
        keep_sp = cv2.dilate((lc == best).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
        spool_rgba[~keep_sp] = 0
    # Extend cylindrical hemp rope drum leftward to x=466 (tucked cleanly behind pulley_spokes & rim)
    sd_im = Image.fromarray(spool_rgba, 'RGBA')
    sdd = ImageDraw.Draw(sd_im, 'RGBA')
    sdd.polygon([(466, 299), (582, 294), (582, 431), (466, 428)], fill=(116, 102, 78, 255))
    sdd.polygon([(466, 299), (582, 294), (582, 326), (466, 330)], fill=(138, 122, 95, 255))
    sdd.polygon([(466, 390), (582, 388), (582, 431), (466, 428)], fill=(86, 74, 54, 255))
    sdd.ellipse([438, 299, 502, 428], fill=(74, 62, 44, 255))
    # Protruding sheared bronze axle pin centered at PULLEY_C (revealed cleanly when wheel pops off in `die`!)
    sdd.ellipse([462, 349, 504, 389], fill=(82, 60, 34, 255))
    sdd.ellipse([468, 355, 496, 383], fill=(134, 102, 58, 255))
    sdd.ellipse([473, 359, 488, 374], fill=(176, 140, 84, 255))
    spool_ext = np.array(sd_im, dtype=np.uint8)
    in_drum_back = (xx >= 442) & (xx <= 582) & (yy >= 294) & (yy <= 431) & ((r_ell <= 94.0) | (xx >= 530))
    spool_final = np.zeros_like(clean)
    spool_final[in_drum_back] = spool_ext[in_drum_back]
    vis_a = spool_rgba[..., 3:4].astype(np.float32) / 255.0
    spool_final[..., :3] = np.clip(spool_final[..., :3] * (1 - vis_a) + spool_rgba[..., :3] * vis_a, 0, 255).astype(np.uint8)
    spool_final[..., 3] = np.maximum(spool_final[..., 3], spool_rgba[..., 3])
    save_part(meta, 'spool_drum', spool_final)

    # 5b. `spool_rope_bands`: crisp flat-gouache diagonal coiled hemp highlight/shadow wraps
    # Sized cleanly INSIDE the visible hemp cylinder (x=572..652, y=300..422) so gentle oscillation
    # during `idle_loop` & `summon` creates an unmistakable high-speed rope reeling feel with ZERO overhang!
    rb_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    rb_im = Image.fromarray(rb_rgba, 'RGBA')
    rbd = ImageDraw.Draw(rb_im, 'RGBA')
    for bx in (574, 594, 614, 634):
        # Diagonal curved rope groove shadow + warm highlight edge matching exact hemp palette
        pts_sh = [
            (bx - 4, 302), (bx + 2, 302),
            (bx + 14, 342), (bx + 16, 384), (bx + 10, 420),
            (bx + 4, 420), (bx + 10, 384), (bx + 8, 342),
        ]
        pts_hi = [
            (bx + 2, 302), (bx + 8, 302),
            (bx + 20, 342), (bx + 22, 384), (bx + 16, 420),
            (bx + 10, 420), (bx + 16, 384), (bx + 14, 342),
        ]
        rbd.polygon(pts_sh, fill=(84, 72, 52, 150))
        rbd.polygon(pts_hi, fill=(208, 192, 156, 130))
    rb_arr = np.array(rb_im, dtype=np.uint8)
    # Soft-clip strictly inside visible hemp rope face (avoid front rim & rear brass flange!)
    rope_clip = (xx >= 572) & (xx <= 650) & (yy >= 300) & (yy <= 422) & (r_ell_r > 102.5)
    rb_arr[~rope_clip, 3] = 0
    # Smooth horizontal taper at x=572..582 and x=640..650 so sliding bands fade smoothly inside flanges
    fade_l = np.clip((xx - 571.0) / 10.0, 0.0, 1.0)
    fade_r = np.clip((651.0 - xx) / 10.0, 0.0, 1.0)
    rb_arr[..., 3] = np.clip(rb_arr[..., 3].astype(np.float32) * fade_l * fade_r, 0, 255).astype(np.uint8)
    save_part(meta, 'spool_rope_bands', rb_arr)

    # 5c. `pulley_spokes`: TRUE un-foreshortened circular 6-spoke brass wheel (plus chamfered hub)!
    # Sample exact warm ochre/brass spoke highlights & shadows from source wheel for 100% style match,
    # centered at exact (PULLEY_C) so spinning 0..360..720deg inside PULLEY_PLANE has ZERO wobble or gap!
    # Also verify exact angular match to the source art's 6 spokes:
    # Let's extract the actual de-foreshortened image first AND blend/clean radial symmetry so spoke tips
    # reach r=91 (tucking cleanly under pulley_rim_outer r_in=82.5) with crisp lineless gouache bevels!
    is_brass_sp = (ac > 100) & (rc > 124) & ((rc - bc) > 40) & (r_ell <= 88.0)
    # Extract de-foreshortened source spokes for visual accuracy reference
    sp_half = 96
    sp_size = sp_half * 2
    sp_src_circ, sp_xy = extract_unfocussed_circular(clean, is_brass_sp.astype(np.float32), PULLEY_C, PULLEY_PLANE, sp_half)

    # Build razor-crisp, symmetrical un-foreshortened circular 6-spoke wheel painted in exact sampled brass
    # gouache palette (aligned to exact source spoke angles: -90, -30, +30, +90, +150, +210 deg!)
    sp_im = Image.new('RGBA', (sp_size, sp_size), (0, 0, 0, 0))
    spd = ImageDraw.Draw(sp_im, 'RGBA')
    sc_c = float(sp_half)
    # Subtle depth shadow bevel behind each spoke (dark bronze extrusion inside wheel)
    for k in range(6):
        ang_deg = -90.0 + k * 60.0
        th = math.radians(ang_deg)
        tx, ty = math.cos(th), math.sin(th)
        nx, ny = -ty, tx
        r0, r1 = 18.0, 91.0
        w0, w1 = 8.5, 16.0
        # Back bevel shadow offset slightly (+4, +2)
        bx_o, by_o = 4.5, 2.0
        pts_back = [
            (sc_c + tx * r0 - nx * w0 + bx_o, sc_c + ty * r0 - ny * w0 + by_o),
            (sc_c + tx * r1 - nx * w1 + bx_o, sc_c + ty * r1 - ny * w1 + by_o),
            (sc_c + tx * r1 + nx * w1 + bx_o, sc_c + ty * r1 + ny * w1 + by_o),
            (sc_c + tx * r0 + nx * w0 + bx_o, sc_c + ty * r0 + ny * w0 + by_o),
        ]
        spd.polygon(pts_back, fill=(104, 77, 45, 255))
        # Main spoke mid-brass body (exact source spoke color)
        pts_mid = [
            (sc_c + tx * r0 - nx * w0, sc_c + ty * r0 - ny * w0),
            (sc_c + tx * r1 - nx * w1, sc_c + ty * r1 - ny * w1),
            (sc_c + tx * r1 + nx * w1, sc_c + ty * r1 + ny * w1),
            (sc_c + tx * r0 + nx * w0, sc_c + ty * r0 + ny * w0),
        ]
        # Subtle tonal variation across opposite spokes so high-speed spin reads dramatically!
        if k % 2 == 0:
            c_mid = (176, 141, 86, 255)
            c_hi = (202, 168, 108, 255)
        else:
            c_mid = (160, 126, 74, 255)
            c_hi = (188, 152, 95, 255)
        spd.polygon(pts_mid, fill=c_mid)
        # Crisp flat-gouache facet highlight along one edge of each tapered spoke
        pts_hi = [
            (sc_c + tx * r0 - nx * w0, sc_c + ty * r0 - ny * w0),
            (sc_c + tx * r1 - nx * w1, sc_c + ty * r1 - ny * w1),
            (sc_c + tx * r1 - nx * (w1 * 0.25), sc_c + ty * r1 - ny * (w1 * 0.25)),
            (sc_c + tx * r0 - nx * (w0 * 0.25), sc_c + ty * r0 - ny * (w0 * 0.25)),
        ]
        spd.polygon(pts_hi, fill=c_hi)
        # Subtle dark rivet dot near outer end of 2 opposite spokes for clear revolution tracking
        rx_p = sc_c + tx * 70.0
        ry_p = sc_c + ty * 70.0
        if k in (0, 3):
            spd.ellipse([rx_p - 3.5, ry_p - 3.5, rx_p + 3.5, ry_p + 3.5], fill=(96, 70, 40, 235))

    # Center chamfered bronze hub cap (shadow collar + warm ochre disc + flat crescent highlight)
    spd.ellipse([sc_c - 22, sc_c - 24, sc_c + 28, sc_c + 26], fill=(98, 72, 42, 255))
    spd.ellipse([sc_c - 24, sc_c - 24, sc_c + 24, sc_c + 24], fill=(176, 142, 86, 255))
    spd.polygon([
        (sc_c - 18, sc_c - 14), (sc_c + 2, sc_c - 22), (sc_c + 18, sc_c - 10),
        (sc_c + 6, sc_c - 6), (sc_c - 10, sc_c - 2),
    ], fill=(208, 174, 114, 255))
    spd.ellipse([sc_c - 21, sc_c - 21, sc_c + 21, sc_c + 21], outline=(146, 114, 66, 160), width=2)

    sp_arr = np.array(sp_im, dtype=np.uint8)
    # Softly blend subtle painterly grain from the source circular spoke image inside solid spoke pixels
    # without breaking clean circular geometry
    sy_g, sx_g = np.mgrid[0:sp_size, 0:sp_size]
    sr = np.hypot(sx_g - sc_c, sy_g - sc_c)
    sp_arr[sr > 91.5] = 0
    # Slight gouache grain modulation so it never looks like flat plastic
    rng = np.random.default_rng(42)
    grain = cv2.GaussianBlur(rng.normal(0.0, 5.5, (sp_size, sp_size)).astype(np.float32), (5, 5), 1.4)
    solid_sp = sp_arr[..., 3] > 0
    for ch in range(3):
        v = sp_arr[..., ch].astype(np.float32) + grain
        sp_arr[..., ch] = np.where(solid_sp, np.clip(v, 0, 255), 0).astype(np.uint8)
    save_full_box(meta, 'pulley_spokes', sp_arr, sp_xy[0], sp_xy[1], tex_scale=0.55)

    # 5d. `pulley_rim_outer`: static extruded 3D front brass wheel rim with CLEAN open oval window
    # (`r_ell > 82.0`) so `pulley_spokes` spins cleanly behind the front rim lip!
    rim_front = (r_ell >= 81.5) & (r_ell <= 102.0)
    rim_extrude = (r_ell_r >= 82.5) & (r_ell_r <= 102.5) & (r_ell > 81.5) & (xx >= cx - 4)
    # Inner chamfered dark-bronze ring wall visible inside top-right/bottom-right opening
    rim_mask = (rim_front | rim_extrude) & (ac > 20)
    # Also smoothly exclude the ochre horizontal belt to the left of x=408
    rim_mask &= (xx >= 407)
    rim_f = cv2.GaussianBlur(rim_mask.astype(np.float32), (3, 3), 0.45)
    rim_rgba = clean.copy()
    rim_rgba[..., 3] = np.clip(ac * rim_f, 0, 255).astype(np.uint8)
    # Crisp up inner rim bevel ring around r_ell=82..86 so spoke junction is razor-clean
    rim_inner_ring = (r_ell >= 80.5) & (r_ell <= 85.0)
    rim_rgba[rim_inner_ring & (rim_rgba[..., 3] < 200)] = (122, 92, 54, 240)
    save_part(meta, 'pulley_rim_outer', rim_rgba)

    # ── 6. Faceted Verdigris Pedestal Body (`pedestal_body`) with clean gouache facet fill ─
    ped_solid = poly_mask((H, W), [
        (312, 144), (462, 152), (484, 272), (508, 495), (512, 566),
        (466, 586), (344, 585), (218, 566), (177, 548), (202, 340), (234, 202), (296, 154),
    ], feather=0.0) > 0.5
    ped_rgba = np.zeros_like(clean)
    # Pre-fill the 3 weathered verdigris trapezoid planes cleanly so ZERO black Telea bleed can happen!
    pd_base = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    pbd = ImageDraw.Draw(pd_base, 'RGBA')
    # Left lit verdigris bevel
    pbd.polygon([(232, 200), (298, 150), (254, 574), (176, 548)], fill=(122, 148, 132, 255))
    # Center front verdigris plane
    pbd.polygon([(296, 144), (402, 150), (424, 586), (250, 574)], fill=(96, 126, 112, 255))
    # Right shaded bronze-verdigris side plane (clearly visible behind spinning left wheel spokes!)
    pbd.polygon([(400, 148), (466, 152), (514, 568), (422, 586)], fill=(84, 86, 78, 255))
    # Subtle warm rust-shadow patch under wheel hub so wheel reads grounded in depth
    pbd.ellipse([416, 286, 526, 452], fill=(66, 70, 64, 150))
    # Ochre riveted belt continuation right behind pulley rim
    pbd.polygon([(398, 348), (502, 350), (506, 405), (398, 403)], fill=(138, 108, 68, 255))
    pbd.polygon([(398, 389), (505, 391), (506, 405), (398, 403)], fill=(108, 84, 52, 255))
    # Subtle bolted claw socket recesses + sheared bolt holes (visible only when claws rip off in `die`!)
    pbd.polygon([(216, 514), (336, 516), (332, 576), (206, 562)], fill=(68, 86, 76, 255))
    pbd.ellipse([236, 534, 248, 546], fill=(34, 40, 42, 255))
    pbd.ellipse([302, 536, 314, 548], fill=(34, 40, 42, 255))
    pbd.polygon([(466, 502), (512, 498), (512, 568), (464, 578)], fill=(60, 62, 58, 255))
    pbd.ellipse([480, 522, 492, 534], fill=(30, 34, 38, 255))
    # Top collar seat shadow under eye_ring
    pbd.ellipse([342, 145, 402, 161], fill=(64, 82, 74, 255))
    # Subtle matte-gouache grain over painted backfill
    ped_final = np.array(pd_base, dtype=np.uint8)
    g_ped = cv2.GaussianBlur(rng.normal(0.0, 4.5, (H, W)).astype(np.float32), (7, 7), 1.8)
    for ch in range(3):
        ped_final[..., ch] = np.clip(ped_final[..., ch].astype(np.float32) + g_ped, 0, 255).astype(np.uint8)

    # Stamp 100% untouched original visible pedestal pixels right on top!
    occ_pulley = (r_ell <= 102.5)
    occ_cfl = (cfl_m > 0.15)
    occ_cfr = (cfr_m > 0.15)
    occ_eye = (m_eye > 0.15) & (yy <= 162)
    occ_bulb = (m_bulb > 0.15)
    occ_dil = cv2.dilate((occ_pulley | occ_cfl | occ_cfr | occ_eye | occ_bulb).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    keep_f = cv2.GaussianBlur((ped_solid & (~occ_dil) & (ac > 128)).astype(np.float32), (5, 5), 1.2)[..., None]
    ped_final[..., :3] = np.clip(ped_final[..., :3] * (1.0 - keep_f) + clean[..., :3] * keep_f, 0, 255).astype(np.uint8)
    ped_final[..., 3] = np.where(ped_solid, 255, 0).astype(np.uint8)
    # Soft anti-aliased original outer edge where unoccluded
    outer_unocc = (~occ_dil) & (cv2.dilate(ped_solid.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0)
    ped_final[outer_unocc & (ac < 250), 3] = clean[outer_unocc & (ac < 250), 3]
    ped_final[~ped_solid] = 0
    save_part(meta, 'pedestal_body', ped_final)

    # ── 7. Lineless Mega Crit Matte-Gouache VFX ────────────────────────────────────────────
    # 7a. V3 Fine brass friction spark slivers (`spark_a`, `spark_b`, `spark_c` — ZERO clipart 4-point stars!)
    def make_fine_sparks(name: str, w: int, h: int, slivers, cx_s: float, cy_s: float):
        im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(im, 'RGBA')
        for pts_out, pts_in, c_out, c_in in slivers:
            d.polygon(pts_out, fill=c_out)
            d.polygon(pts_in, fill=c_in)
        save_full_box(meta, name, np.array(im), cx_s - w / 2, cy_s - h / 2, tex_scale=0.55)

    make_fine_sparks(
        'spark_a', 72, 36,
        [
            ([(8, 19), (34, 13), (64, 18), (36, 23)], [(20, 19), (36, 16), (52, 18), (36, 20)], (248, 178, 52, 235), (255, 242, 182, 255)),
            ([(24, 9), (38, 6), (52, 10), (38, 12)], [(30, 9), (38, 8), (46, 10), (38, 11)], (255, 198, 72, 215), (255, 248, 204, 240)),
        ],
        374.5, 70.9,
    )
    make_fine_sparks(
        'spark_b', 64, 36,
        [
            ([(10, 24), (32, 13), (56, 15), (36, 25)], [(20, 21), (34, 16), (48, 17), (34, 22)], (242, 152, 38, 230), (255, 234, 156, 250)),
            ([(18, 10), (28, 7), (38, 10), (28, 12)], [(23, 10), (28, 8), (33, 10), (28, 11)], (252, 186, 62, 210), (255, 242, 188, 235)),
        ],
        374.5, 70.9,
    )
    # `spark_c`: fine tangential brass spark flecks flicking off spinning drum/flywheel rim (NOT a clipart star!)
    make_fine_sparks(
        'spark_c', 68, 44,
        [
            ([(8, 28), (32, 18), (58, 14), (36, 24)], [(18, 25), (34, 19), (48, 17), (34, 22)], (246, 184, 58, 230), (255, 244, 188, 250)),
            ([(26, 34), (42, 29), (58, 27), (44, 33)], [(32, 32), (42, 30), (50, 29), (42, 31)], (238, 158, 42, 210), (255, 232, 154, 235)),
            ([(18, 14), (28, 9), (38, 10), (28, 15)], [(23, 13), (28, 11), (33, 11), (28, 13)], (252, 206, 84, 220), (255, 248, 208, 240)),
        ],
        481.5, 369.0,
    )

    # 7b. smoke_a / smoke_b (flat slate-cream angular gouache wisps for `die`)
    def make_smoke(name: str, w: int, h: int, polys, cx_s: float, cy_s: float):
        im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(im, 'RGBA')
        for pts, col in polys:
            d.polygon(pts, fill=col)
        save_full_box(meta, name, np.array(im), cx_s - w / 2, cy_s - h / 2, tex_scale=0.45)

    make_smoke(
        'smoke_a', 200, 170,
        [
            ([(24, 118), (12, 76), (46, 34), (104, 18), (162, 36), (188, 80), (170, 126), (118, 152), (58, 148)], (104, 112, 120, 232)),
            ([(38, 102), (34, 68), (66, 36), (118, 28), (162, 52), (166, 86), (128, 108), (74, 114)], (152, 158, 160, 240)),
            ([(58, 72), (76, 44), (120, 38), (146, 58), (116, 76), (78, 80)], (198, 200, 194, 240)),
        ],
        355.0, 260.0,
    )
    make_smoke(
        'smoke_b', 164, 146,
        [
            ([(18, 96), (16, 56), (52, 22), (104, 16), (146, 44), (150, 92), (116, 128), (54, 126)], (92, 100, 108, 226)),
            ([(34, 84), (36, 52), (68, 28), (112, 30), (134, 60), (112, 90), (62, 94)], (142, 148, 152, 236)),
            ([(56, 58), (78, 38), (108, 42), (112, 62), (76, 68)], (188, 190, 184, 236)),
        ],
        390.0, 310.0,
    )

    # 7c. bolt_shard_a / bolt_shard_b (faceted dark-iron & ochre rivet bolts for `die`)
    ba = Image.new('RGBA', (54, 48), (0, 0, 0, 0))
    bad = ImageDraw.Draw(ba, 'RGBA')
    bad.polygon([(6, 20), (18, 8), (38, 10), (48, 24), (34, 40), (14, 38)], fill=(54, 60, 68, 255))
    bad.polygon([(8, 20), (18, 8), (38, 10), (32, 24), (16, 24)], fill=(96, 104, 116, 255))
    bad.polygon([(18, 14), (30, 15), (28, 22), (16, 21)], fill=(138, 146, 158, 255))
    save_full_box(meta, 'bolt_shard_a', np.array(ba), 255.0 - 27, 535.0 - 24, tex_scale=0.55)

    bb = Image.new('RGBA', (58, 42), (0, 0, 0, 0))
    bbd = ImageDraw.Draw(bb, 'RGBA')
    bbd.polygon([(4, 18), (22, 6), (52, 14), (48, 30), (20, 36), (6, 28)], fill=(124, 94, 56, 255))
    bbd.polygon([(6, 18), (22, 6), (50, 14), (36, 22), (16, 20)], fill=(178, 142, 86, 255))
    bbd.polygon([(20, 11), (36, 14), (32, 18), (18, 16)], fill=(214, 180, 118, 255))
    save_full_box(meta, 'bolt_shard_b', np.array(bb), 495.0 - 29, 530.0 - 21, tex_scale=0.55)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[corsair_zipline] Extracted {len(meta)} parts into {PARTS}')
    for k, v in meta.items():
        print(f'  {k:20s}: src=({v["x"]:6.1f},{v["y"]:6.1f}) {v["w"]:5.1f}x{v["h"]:5.1f}  png={v["pw"]:3d}x{v["ph"]:3d}')


if __name__ == '__main__':
    main()
