"""V2 Precision Ring-vs-Sphere Layer Extraction & Atmospheric VFX Builder for ThingsTwinAstrolabe (双面星盘卫).

Upgrades V1's fused planet+ring sticker into a true multi-depth celestial satellite rig:
  - Separates BOTH `astrolabe_sun_planet_rgba.png` and `astrolabe_moon_planet_rgba.png` into:
      1. `*_ring_back`       : Back astrolabe ring arcs with ambient-occluded behind-sphere tucks
                               (allows ±18 deg independent gyroscopic ring precession with ZERO gap!)
      2. `*_planet_sphere`   : Central cratered rocky planetoid sphere with the front-ring stripe
                               cleanly stone-inpainted (ZERO gold/silver ghosting!)
      3. `*_fissure_glow`    : Additive glowing molten lava veins (Sun) / cyan frost rifts (Moon)
                               drawn ON the sphere and UNDER the front ring!
      4. `*_ring_front`      : Razor-clean front graduated brass / moon-phase silver astrolabe arc
      5. `*_sat_ul`, `*_sat_lr`: Independent orbiting ember / frost moonlets
      6. `*_finial`          : Bottom hanging bronze plumb-bob / silver crescent pendulum
  - Aligns BOTH hemispheres to the EXACT same spherical center (512, 494) on a unified 1024x1080 canvas
    (ORIGIN = (512, 1060)) so Dawn/Dusk Terminator flips crossfade with zero spatial pop!
  - Synthesizes soft hand-painted atmospheric VFX layers (`ground_shadow`, `sun_halo_glow`, `moon_halo_glow`,
    `terminator_sweep`, `solar_arc_fx`, `lunar_ring_fx`).
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC_DIR = HERE / 'source'
PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

SUN_SRC = SRC_DIR / 'astrolabe_sun_planet_rgba.png'
MOON_SRC = SRC_DIR / 'astrolabe_moon_planet_rgba.png'

CANVAS_W = 1024
CANVAS_H = 1080
CENTER_X = 512
CENTER_Y = 494
FLOOR_Y = 1060


def crop_and_save(name: str, rgba: np.ndarray, pad: int = 4) -> dict:
    ys, xs = np.where(rgba[..., 3] > 0)
    assert len(xs) > 0, f'Part {name} is empty!'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, 'RGBA').save(PARTS_DIR / f'{name}.png')
    return {
        'name': name,
        'x': x0,
        'y': y0,
        'w': int(x1 - x0),
        'h': int(y1 - y0),
        'cx': round(float(xs.mean()), 2),
        'cy': round(float(ys.mean()), 2),
    }


def extract_components(rgba: np.ndarray, min_area: int = 200) -> list[dict]:
    mask = (rgba[..., 3] > 20).astype(np.uint8)
    n, labels, stats, cents = cv2.connectedComponentsWithStats(mask, 8)
    out = []
    for i in range(1, n):
        area = int(stats[i, cv2.CC_STAT_AREA])
        if area < min_area:
            continue
        x = int(stats[i, cv2.CC_STAT_LEFT])
        y = int(stats[i, cv2.CC_STAT_TOP])
        w = int(stats[i, cv2.CC_STAT_WIDTH])
        h = int(stats[i, cv2.CC_STAT_HEIGHT])
        out.append({
            'id': i,
            'area': area,
            'mask': (labels == i),
            'cx': float(cents[i][0]),
            'cy': float(cents[i][1]),
            'x0': x, 'y0': y, 'x1': x + w, 'y1': y + h,
        })
    return sorted(out, key=lambda c: c['area'], reverse=True)


def place_rgba_shifted(src: np.ndarray, dx: int, dy: int) -> np.ndarray:
    canvas = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    h, w = src.shape[:2]
    sx0 = max(0, -dx)
    sy0 = max(0, -dy)
    dx0 = max(0, dx)
    dy0 = max(0, dy)
    cw = min(w - sx0, CANVAS_W - dx0)
    ch = min(h - sy0, CANVAS_H - dy0)
    if cw > 0 and ch > 0:
        canvas[dy0:dy0 + ch, dx0:dx0 + cw] = src[sy0:sy0 + ch, sx0:sx0 + cw]
    return canvas


def place_mask_shifted(src: np.ndarray, mask: np.ndarray, dx: int, dy: int) -> np.ndarray:
    masked = np.zeros_like(src)
    masked[mask] = src[mask]
    return place_rgba_shifted(masked, dx, dy)


def classify_planet_parts(comps: list[dict], label: str) -> tuple[dict, dict, dict, dict]:
    assert len(comps) == 4, f'Expected 4 clean {label} CCs, got {len(comps)}'
    planet = comps[0]
    rest = comps[1:]
    finial = max(rest, key=lambda c: c['cy'])
    moons = [c for c in rest if c['id'] != finial['id']]
    moons.sort(key=lambda c: c['cx'])
    sat_ul, sat_lr = moons[0], moons[1]
    assert sat_ul['cx'] < 400 and sat_ul['cy'] < 350, f'Unexpected {label} UL moonlet pos: {sat_ul}'
    assert sat_lr['cx'] > 650 and sat_lr['cy'] > 650, f'Unexpected {label} LR moonlet pos: {sat_lr}'
    return planet, sat_ul, sat_lr, finial


def decompose_ring_and_sphere(tag: str, im: np.ndarray, main_mask: np.ndarray) -> dict:
    """Decompose the ringed planetoid CC into:
      - sphere_rgba:      Clean stone-inpainted spherical planetoid
      - ring_front_rgba:  Pure metal front astrolabe arc (with painted dark ink rims)
      - ring_back_rgba:   Pure metal back astrolabe arc (with smooth behind-sphere AO tuck)
      - fissure_rgba:     Additive molten lava / cyan frost crack bloom
      - scx, scy, sr:     Exact fitted sphere center & radius in source coordinates
    """
    h, w = im.shape[:2]
    inv = (~main_mask).astype(np.uint8)
    hn, hlabels, hstats, hcents = cv2.connectedComponentsWithStats(inv, 8)
    holes = []
    for hi in range(1, hn):
        area = int(hstats[hi, cv2.CC_STAT_AREA])
        if 400 < area < 100000:
            holes.append((hi, area, hlabels == hi, hcents[hi]))
    assert len(holes) == 2, f'{tag}: expected 2 sky holes between sphere and ring, got {len(holes)}'
    holes.sort(key=lambda x: x[3][1])
    hole_ur, hole_ll = holes[0][2], holes[1][2]

    dist = cv2.distanceTransform(main_mask.astype(np.uint8), cv2.DIST_L2, 5)
    _, maxVal, _, maxLoc = cv2.minMaxLoc(dist)
    cx0, cy0, r0 = float(maxLoc[0]), float(maxLoc[1]), float(maxVal)

    contours, _ = cv2.findContours(main_mask.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cnt = max(contours, key=cv2.contourArea)[:, 0, :].astype(np.float64)

    h_pts = []
    for hm in (hole_ur, hole_ll):
        hc, _ = cv2.findContours(hm.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
        hpts = max(hc, key=cv2.contourArea)[:, 0, :].astype(np.float64)
        d = np.hypot(hpts[:, 0] - cx0, hpts[:, 1] - cy0)
        h_pts.append(hpts[d < r0 + 22])

    ang = np.degrees(np.arctan2(cnt[:, 1] - cy0, cnt[:, 0] - cx0))
    d_cnt = np.hypot(cnt[:, 0] - cx0, cnt[:, 1] - cy0)
    sphere_edge_mask = (
        (((ang > -165) & (ang < -72)) | ((ang > 25) & (ang < 88)))
        & (np.abs(d_cnt - r0) < 28)
    )
    sphere_pts = np.vstack([cnt[sphere_edge_mask]] + h_pts)

    A = np.column_stack([2 * sphere_pts[:, 0], 2 * sphere_pts[:, 1], np.ones(len(sphere_pts))])
    b = sphere_pts[:, 0] ** 2 + sphere_pts[:, 1] ** 2
    sol, _, _, _ = np.linalg.lstsq(A, b, rcond=None)
    scx, scy = float(sol[0]), float(sol[1])
    sr = float(math.sqrt(sol[2] + scx * scx + scy * scy))

    ring_outer_pts = cnt[np.hypot(cnt[:, 0] - scx, cnt[:, 1] - scy) > sr + 14]
    ell_outer = cv2.fitEllipse(ring_outer_pts.astype(np.float32))
    ring_inner_pts = []
    for hm in (hole_ur, hole_ll):
        hc, _ = cv2.findContours(hm.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
        hpts = max(hc, key=cv2.contourArea)[:, 0, :].astype(np.float64)
        d = np.hypot(hpts[:, 0] - scx, hpts[:, 1] - scy)
        ring_inner_pts.append(hpts[d > sr + 12])
    ring_inner_pts = np.vstack(ring_inner_pts)

    yy, xx = np.mgrid[0:h, 0:w].astype(np.float64)
    dist_s = np.hypot(xx - scx, yy - scy)

    ur_y, ur_x = np.where(hole_ur)
    ll_y, ll_x = np.where(hole_ll)
    p_ur = np.array([ur_x.mean(), ur_y.mean()])
    p_ll = np.array([ll_x.mean(), ll_y.mean()])
    axis_vec = p_ur - p_ll
    axis_vec /= np.linalg.norm(axis_vec)
    norm_vec = np.array([-axis_vec[1], axis_vec[0]])
    if norm_vec[0] < 0:
        norm_vec = -norm_vec

    (ecx, ecy), (ew, eh), eang = ell_outer
    a_out = max(ew, eh) * 0.5
    b_out = min(ew, eh) * 0.5
    theta = math.radians(eang if ew >= eh else eang + 90.0)
    ca, sa = math.cos(theta), math.sin(theta)
    if ca * axis_vec[0] + sa * axis_vec[1] < 0:
        ca, sa = -ca, -sa
    na, nb = -sa, ca
    if na * norm_vec[0] + nb * norm_vec[1] < 0:
        na, nb = -na, -nb

    du = (xx - ecx) * ca + (yy - ecy) * sa
    dv = (xx - ecx) * na + (yy - ecy) * nb

    ri_du = (ring_inner_pts[:, 0] - ecx) * ca + (ring_inner_pts[:, 1] - ecy) * sa
    ri_dv = (ring_inner_pts[:, 0] - ecx) * na + (ring_inner_pts[:, 1] - ecy) * nb
    r_inner_est = float(np.median(np.sqrt((ri_du / a_out) ** 2 + (ri_dv / b_out) ** 2)))
    a_in = a_out * r_inner_est
    b_in = b_out * r_inner_est

    gray = cv2.cvtColor(im[..., :3], cv2.COLOR_RGB2GRAY).astype(np.float32)
    us = np.linspace(-a_out * 0.90, a_out * 0.90, 141)
    v_out_pred = b_out * np.sqrt(np.clip(1.0 - (us / a_out) ** 2, 0.0, 1.0))
    v_in_pred = b_in * np.sqrt(np.clip(1.0 - (us / max(a_in, 1.0)) ** 2, 0.0, 1.0))

    v_in_meas = []
    v_out_meas = []
    for idx_u, uval in enumerate(us):
        v_pred_o = v_out_pred[idx_u]
        v_pred_i = v_in_pred[idx_u]
        vs = np.linspace(v_pred_i - 50, v_pred_o + 40, 260)
        xs = ecx + uval * ca + vs * na
        ys = ecy + uval * sa + vs * nb
        xi = np.clip(np.round(xs).astype(int), 0, w - 1)
        yi = np.clip(np.round(ys).astype(int), 0, h - 1)
        g_line = gray[yi, xi]
        a_line = im[yi, xi, 3]

        if abs(uval) > sr * 0.78:
            ok = np.where(a_line > 128)[0]
            if len(ok) > 4:
                v_out_meas.append((uval, float(vs[ok[-1]])))
                hole_in = np.where((a_line < 50) & (vs < vs[ok[-1]] - 15))[0]
                if len(hole_in) > 0:
                    v_in_meas.append((uval, float(vs[hole_in[-1]])))
        else:
            o_win = (vs >= v_pred_o - 14) & (vs <= v_pred_o + 22)
            i_win = (vs >= v_pred_i - 28) & (vs <= v_pred_i + 14)
            if np.any(o_win):
                g_inside = np.roll(g_line, 8)
                score_o = (g_inside - g_line) - 0.55 * g_line - 0.6 * np.abs(vs - (v_pred_o + 2))
                score_o[~o_win] = -1e9
                v_out_meas.append((uval, float(vs[int(np.argmax(score_o))])))
            if np.any(i_win):
                g_ring_side = np.roll(g_line, -8)
                score_i = (g_ring_side - g_line) - 0.55 * g_line - 0.6 * np.abs(vs - (v_pred_i - 16))
                score_i[~i_win] = -1e9
                v_in_meas.append((uval, float(vs[int(np.argmax(score_i))])))

    def fit_offset(arr, a_ref, b_ref):
        u_a = np.array([p[0] for p in arr])
        v_a = np.array([p[1] for p in arr])
        v_el = b_ref * np.sqrt(np.clip(1.0 - (u_a / a_ref) ** 2, 0.0, 1.0))
        dv_res = v_a - v_el
        med = float(np.median(dv_res))
        keep = np.abs(dv_res - med) < 16.0
        if keep.sum() >= 6:
            return np.polyfit(u_a[keep] / a_ref, dv_res[keep], 2)
        return np.array([0.0, 0.0, med])

    poly_out = fit_offset(v_out_meas, a_out, b_out)
    poly_in = fit_offset(v_in_meas, a_in, b_in)

    u_norm_out = np.clip(du / a_out, -1.0, 1.0)
    u_norm_in = np.clip(du / a_in, -1.0, 1.0)
    inside_a_out = np.abs(du) <= a_out
    inside_a_in = np.abs(du) <= a_in
    s_out = np.sqrt(np.clip(1.0 - u_norm_out ** 2, 0.0, 1.0))
    s_in = np.sqrt(np.clip(1.0 - u_norm_in ** 2, 0.0, 1.0))

    v_out_front = np.where(inside_a_out, b_out * s_out + np.polyval(poly_out, u_norm_out) * s_out, -1.0)
    v_in_front = np.where(inside_a_in, b_in * s_in + np.polyval(poly_in, u_norm_in) * s_in, 0.0)

    # 1. RING FRONT MASK (razor-clean along painted dark ink rims; sun's brass ring has thicker inner bevel!)
    if tag == 'sun':
        out_pad, in_pad = 0.2, 23.5
    else:
        out_pad, in_pad = 1.8, 3.0

    in_front_band = (
        main_mask
        & (dv >= -12.0)
        & (
            (dist_s > sr + 4.0)
            | ((dv >= v_in_front - in_pad) & (dv <= v_out_front + out_pad) & inside_a_out)
        )
    )
    n_f, lbl_f, st_f, _ = cv2.connectedComponentsWithStats(in_front_band.astype(np.uint8), 8)
    best_f = 1 + int(np.argmax(st_f[1:, cv2.CC_STAT_AREA]))
    ring_front_mask = (lbl_f == best_f)

    # 2. RING BACK MASK: strictly the 2 protruding back-arc loops + smooth behind-sphere AO tuck!
    ell_r = np.sqrt((du / a_out) ** 2 + (dv / b_out) ** 2)
    ring_back_cand = main_mask & (dist_s > sr - 1.0) & (dv < 8.0) & (np.abs(du) > sr * 0.58) & (ell_r >= r_inner_est - 0.14)
    n_b, lbl_b, st_b, _ = cv2.connectedComponentsWithStats(ring_back_cand.astype(np.uint8), 8)
    ring_back_raw = np.zeros_like(ring_back_cand)
    for bi in range(1, n_b):
        if st_b[bi, cv2.CC_STAT_AREA] >= 1500:
            ring_back_raw |= (lbl_b == bi)

    ring_back_rgba = np.zeros_like(im)
    ring_back_rgba[ring_back_raw] = im[ring_back_raw]
    tuck_r_in = r_inner_est - (0.04 if tag == 'sun' else 0.01)
    tuck_zone = (
        (dv < 2.0)
        & (ell_r >= tuck_r_in)
        & (ell_r <= 1.005)
        & (dist_s <= sr + 4.0)
        & (dist_s >= sr - 68.0)
        & (np.abs(du) > sr * 0.42)
        & (~ring_back_raw)
    )
    if np.any(tuck_zone) and np.any(ring_back_raw):
        _, idx_labels = cv2.distanceTransformWithLabels(
            (~ring_back_raw).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL
        )
        by, bx = np.where(ring_back_raw)
        ty, tx = np.where(tuck_zone)
        lbls = np.clip(idx_labels[ty, tx] - 1, 0, len(by) - 1)
        sampled = im[by[lbls], bx[lbls]].astype(np.float32)
        depth_in = np.clip((sr - dist_s[ty, tx]) / 68.0, 0.0, 1.0)
        sampled[:, :3] *= (1.0 - 0.35 * depth_in)[:, None]
        sampled[:, 3] = 255.0 * (1.0 - np.clip((depth_in - 0.72) / 0.28, 0.0, 1.0))
        ring_back_rgba[ty, tx] = np.clip(sampled, 0, 255).astype(np.uint8)

    ring_front_rgba = np.zeros_like(im)
    ring_front_rgba[ring_front_mask] = im[ring_front_mask]
    rf_f = cv2.GaussianBlur(ring_front_mask.astype(np.float32), (3, 3), 0.7)
    over_sphere = dist_s <= sr + 2.0
    rf_alpha = np.where(
        over_sphere,
        np.minimum(im[..., 3].astype(np.float32), rf_f * 255.0),
        np.where(ring_front_mask, im[..., 3].astype(np.float32), 0.0),
    )
    ring_front_rgba[..., 3] = np.clip(rf_alpha, 0, 255).astype(np.uint8)
    ring_front_rgba[ring_front_rgba[..., 3] == 0] = 0

    # 3. SEAMLESS STONE-INPAINTED PLANET SPHERE!
    sphere_raw_mask = main_mask & (dist_s <= sr + 10.0) & (~((dist_s > sr + 1.0) & (np.abs(du) > sr * 0.72)))
    sphere_full_mask = (sphere_raw_mask & (~ring_front_mask)) | (ring_front_mask & (dist_s <= sr - 1.5))
    sphere_full_mask = cv2.morphologyEx(
        sphere_full_mask.astype(np.uint8),
        cv2.MORPH_CLOSE,
        cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9)),
    ) > 0

    k_ex = 39 if tag == 'sun' else 29
    excl_kern = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (k_ex, k_ex))
    inpaint_zone = (cv2.dilate(ring_front_mask.astype(np.uint8), excl_kern) > 0) & sphere_full_mask
    valid_rock = sphere_full_mask & (~inpaint_zone)

    _, rock_idx = cv2.distanceTransformWithLabels((~valid_rock).astype(np.uint8), cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    ry, rx = np.where(valid_rock)
    pad_rgb = im[..., :3].copy()
    oy, ox = np.where(~sphere_full_mask)
    olbl = np.clip(rock_idx[oy, ox] - 1, 0, len(ry) - 1)
    pad_rgb[oy, ox] = im[ry[olbl], rx[olbl], :3]

    bgr = cv2.cvtColor(pad_rgb, cv2.COLOR_RGB2BGR)
    telea_bgr = cv2.inpaint(bgr, inpaint_zone.astype(np.uint8) * 255, inpaintRadius=28, flags=cv2.INPAINT_TELEA)
    telea_rgb = cv2.cvtColor(telea_bgr, cv2.COLOR_BGR2RGB).astype(np.float32)

    rng = np.random.default_rng(101 if tag == 'sun' else 202)
    coarse_grain = cv2.GaussianBlur(rng.normal(0.0, 9.5, size=(h, w)).astype(np.float32), (11, 11), 3.0)[..., None]
    fine_grain = cv2.GaussianBlur(rng.normal(0.0, 4.2, size=(h, w)).astype(np.float32), (3, 3), 0.9)[..., None]
    lum = np.mean(telea_rgb, axis=2, keepdims=True) / 255.0
    textured_rgb = np.clip(telea_rgb + (coarse_grain + fine_grain) * (0.35 + 0.65 * lum), 0, 255)

    blend = cv2.GaussianBlur(inpaint_zone.astype(np.float32), (11, 11), 2.8)[..., None]
    final_rgb = np.clip(im[..., :3].astype(np.float32) * (1.0 - blend) + textured_rgb * blend, 0, 255).astype(np.uint8)

    sphere_rgba = np.zeros_like(im)
    sphere_rgba[..., :3] = final_rgb
    alpha = np.where(sphere_full_mask, np.maximum(im[..., 3], (inpaint_zone.astype(np.uint8) * 255)), 0)
    sp_f = cv2.GaussianBlur(sphere_full_mask.astype(np.float32), (3, 3), 0.7)
    alpha_aa = np.where(inpaint_zone, np.clip(sp_f * 255.0, 0, 255), alpha.astype(np.float32))
    dist_edge = cv2.distanceTransform(sphere_full_mask.astype(np.uint8), cv2.DIST_L2, 5)
    rim_ink = (dist_edge > 0) & (dist_edge <= 3.2) & inpaint_zone
    sphere_rgba[rim_ink, :3] = (sphere_rgba[rim_ink, :3].astype(np.float32) * 0.36).astype(np.uint8)
    sphere_rgba[..., 3] = np.clip(alpha_aa, 0, 255).astype(np.uint8)
    sphere_rgba[sphere_rgba[..., 3] == 0] = 0

    # 4. ADDITIVE FISSURE GLOW (drawn on sphere, beneath front ring!)
    rgb = sphere_rgba[..., :3].astype(np.float32)
    sa_ok = (sphere_rgba[..., 3] > 200).astype(np.float32)
    r, gg, bb = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    if tag == 'sun':
        warm = np.clip((r - 195.0) / 55.0, 0.0, 1.0) * np.clip((gg - 90.0) / 110.0, 0.0, 1.0) * np.clip((r - bb - 100.0) / 90.0, 0.0, 1.0)
        hot = np.clip((r - 220.0) / 35.0, 0.0, 1.0) * np.clip((gg - 150.0) / 80.0, 0.0, 1.0) * np.clip((gg - bb - 55.0) / 90.0, 0.0, 1.0)
        fmask = np.clip(warm * 0.72 + hot * 0.95, 0.0, 1.0) * sa_ok
        core_col = np.array([255.0, 198.0, 68.0], dtype=np.float32)
    else:
        cyan = np.clip((bb - 170.0) / 65.0, 0.0, 1.0) * np.clip((bb - r - 14.0) / 36.0, 0.0, 1.0) * np.clip((gg - r - 6.0) / 28.0, 0.0, 1.0)
        fmask = np.clip(cyan * 1.45, 0.0, 1.0) * sa_ok
        core_col = np.array([154.0, 240.0, 255.0], dtype=np.float32)

    sharp = cv2.GaussianBlur(fmask, (5, 5), 1.4)
    halo = cv2.GaussianBlur(fmask, (23, 23), 7.0)
    glow_i = np.clip(sharp * 0.95 + halo * 0.68, 0.0, 1.0)
    glow_i[glow_i < 0.015] = 0.0
    fissure_rgba = np.zeros_like(im)
    for ch in range(3):
        fissure_rgba[..., ch] = np.clip(core_col[ch], 0, 255).astype(np.uint8)
    fissure_rgba[..., 3] = np.clip(glow_i * 240.0, 0, 255).astype(np.uint8)

    # Split back ring into 2 compact loops (upper-right & lower-left) so bounding boxes drop by 80%
    # and the entire V2 atlas packs cleanly into a single 2048x2048 page at full 1:1 resolution!
    ur_mask = (xx - scx) >= (yy - scy)  # diagonal separating upper-right half from lower-left half
    ring_back_ur = np.zeros_like(ring_back_rgba)
    ring_back_ll = np.zeros_like(ring_back_rgba)
    ring_back_ur[ur_mask] = ring_back_rgba[ur_mask]
    ring_back_ll[~ur_mask] = ring_back_rgba[~ur_mask]

    return {
        'sphere': sphere_rgba,
        'ring_front': ring_front_rgba,
        'ring_back_ur': ring_back_ur,
        'ring_back_ll': ring_back_ll,
        'fissure': fissure_rgba,
        'scx': scx,
        'scy': scy,
        'sr': sr,
    }


def build_soft_radial_glow(
    cx: float,
    cy: float,
    rx: float,
    ry: float,
    rgb_inner: tuple[int, int, int],
    rgb_outer: tuple[int, int, int],
    max_alpha: float = 220.0,
) -> np.ndarray:
    canvas = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:CANVAS_H, 0:CANVAS_W].astype(np.float32)
    r = np.sqrt(((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2)
    t = np.clip(1.0 - r, 0.0, 1.0)
    falloff = (t ** 1.85) * max_alpha
    falloff[falloff < 3.0] = 0.0
    mix = np.clip(r, 0.0, 1.0)
    for ch in range(3):
        canvas[..., ch] = np.clip(rgb_inner[ch] * (1.0 - mix) + rgb_outer[ch] * mix, 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(falloff, 0, 255).astype(np.uint8)
    return canvas


def build_terminator_wave(cx: float, cy: float, angle_deg: float = -40.0) -> np.ndarray:
    """Rich spherical curved Dawn/Dusk Terminator Light Wave aligned with the astrolabe ring axis."""
    canvas = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:CANVAS_H, 0:CANVAS_W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)
    u = dx * ca + dy * sa
    v = -dx * sa + dy * ca

    # Spherical bow matching the planet's curvature
    v_curved = v - 0.00032 * (u ** 2)

    long_falloff = np.clip(1.0 - (u / 410.0) ** 2, 0.0, 1.0) ** 1.35
    razor_core = np.exp(-((v_curved / 18.0) ** 2))
    inner_band = 0.72 * np.exp(-((v_curved / 42.0) ** 2))
    wide_aura = 0.42 * np.exp(-((v_curved / 96.0) ** 2))
    intensity = np.clip((razor_core + inner_band + wide_aura) * long_falloff, 0.0, 1.0)
    intensity[intensity < 0.014] = 0.0

    canvas[..., 0] = 255
    canvas[..., 1] = 252
    canvas[..., 2] = 246
    canvas[..., 3] = np.clip(intensity * 248.0, 0, 255).astype(np.uint8)
    return canvas


def build_solar_arc_fx(cx: float = 340.0, cy: float = CENTER_Y) -> np.ndarray:
    """Sweeping curved molten Solar Sear crescent slash arc facing leftward!"""
    canvas = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:CANVAS_H, 0:CANVAS_W].astype(np.float32)
    # Left-facing curved shock crescent centered at (cx + 185, cy) with outer radius ~290
    ox = cx + 185.0
    oy = cy
    dx = xx - ox
    dy = yy - oy
    r = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)  # left is ±pi
    # Distance from straight-left angle (±pi)
    d_left = np.abs(np.arctan2(np.sin(ang - math.pi), np.cos(ang - math.pi)))
    ang_env = np.clip(1.0 - (d_left / 1.28) ** 2, 0.0, 1.0) ** 1.55
    # Tapered thickness: widest at leading edge (d_left = 0), razor thin at upper/lower horns!
    width = 34.0 * (0.28 + 0.72 * ang_env)
    r_target = 278.0 - 18.0 * (1.0 - ang_env)
    radial_core = np.exp(-(((r - r_target) / np.maximum(width * 0.48, 4.0)) ** 2))
    radial_glow = 0.58 * np.exp(-(((r - (r_target - 14.0)) / np.maximum(width * 1.45, 10.0)) ** 2))
    intensity = np.clip((radial_core + radial_glow) * ang_env, 0.0, 1.0)
    intensity[intensity < 0.015] = 0.0

    # Hot white-gold core fading into blazing amber-orange rim
    core_w = np.clip(radial_core * ang_env, 0.0, 1.0)
    canvas[..., 0] = 255
    canvas[..., 1] = np.clip(138.0 + 112.0 * core_w, 0, 255).astype(np.uint8)
    canvas[..., 2] = np.clip(32.0 + 195.0 * (core_w ** 1.4), 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(intensity * 245.0, 0, 255).astype(np.uint8)
    return canvas


def build_lunar_ring_fx(cx: float = CENTER_X, cy: float = CENTER_Y) -> np.ndarray:
    """Concentric icy-cyan Lunar Veil frost barrier ripple expanding radially around the planetoid."""
    canvas = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:CANVAS_H, 0:CANVAS_W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    # Crisp glowing frost ring at R=325 + softer inner crystalline echo at R=262
    outer_ring = np.exp(-(((r - 328.0) / 18.0) ** 2))
    outer_aura = 0.52 * np.exp(-(((r - 324.0) / 48.0) ** 2))
    inner_echo = 0.48 * np.exp(-(((r - 262.0) / 13.0) ** 2))
    # Subtle 6-fold icy crystalline shimmer around the ring
    ang = np.arctan2(dy, dx)
    shimmer = 0.86 + 0.14 * np.cos(6.0 * ang)
    intensity = np.clip((outer_ring + outer_aura + inner_echo) * shimmer, 0.0, 1.0)
    intensity[intensity < 0.014] = 0.0

    core_w = np.clip(outer_ring + 0.5 * inner_echo, 0.0, 1.0)
    canvas[..., 0] = np.clip(108.0 + 135.0 * core_w, 0, 255).astype(np.uint8)
    canvas[..., 1] = np.clip(212.0 + 42.0 * core_w, 0, 255).astype(np.uint8)
    canvas[..., 2] = 255
    canvas[..., 3] = np.clip(intensity * 238.0, 0, 255).astype(np.uint8)
    return canvas


def build_clean_ring_ribbon_360(tag: str, rf: np.ndarray, rbu: np.ndarray, rbl: np.ndarray) -> np.ndarray:
    """Extract a 100% uniform, notch-free, periodic 360° polar ring ribbon (512x64 RGBA) directly from
    the hand-painted front astrolabe arc for true 3D gimbal + equatorial spin during 180° flips!"""
    comb = np.maximum(rf[..., 3], np.maximum(rbu[..., 3], rbl[..., 3])) > 30
    contours, _ = cv2.findContours(comb.astype(np.uint8), cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    cnt = max(contours, key=cv2.contourArea)[:, 0, :].astype(np.float32)
    (ecx, ecy), (ew, eh), eang = cv2.fitEllipse(cnt)
    a_out = max(ew, eh) * 0.5
    b_out = min(ew, eh) * 0.5
    theta = math.radians(eang if ew >= eh else eang + 90.0)
    ca, sa = math.cos(theta), math.sin(theta)
    if ca < 0:
        ca, sa = -ca, -sa
    na, nb = -sa, ca
    if nb < 0:
        na, nb = -na, -nb

    H_r = 64
    N_src = 260
    phis_src = np.linspace(0.17 * math.pi, 0.83 * math.pi, N_src)
    rs_scan = np.linspace(0.55, 1.15, 240)
    trim_out = 0.012 if tag == 'sun' else 0.004

    cols = []
    for phi in phis_src:
        cph, sph = math.cos(phi), math.sin(phi)
        xs = (ecx + (a_out * rs_scan) * cph * ca + (b_out * rs_scan) * sph * na).astype(np.float32)
        ys = (ecy + (a_out * rs_scan) * cph * sa + (b_out * rs_scan) * sph * nb).astype(np.float32)
        ray = cv2.remap(rf, xs[:, None], ys[:, None], cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))[:, 0, :]
        ok = np.where(ray[:, 3] > 140)[0]
        if len(ok) < 10:
            continue
        r0 = rs_scan[ok[0]] + 0.004
        r1 = rs_scan[ok[-1]] - trim_out
        if r1 <= r0 + 0.04:
            continue
        rs_norm = np.linspace(r0, r1, H_r)
        xs_n = (ecx + (a_out * rs_norm) * cph * ca + (b_out * rs_norm) * sph * na).astype(np.float32)
        ys_n = (ecy + (a_out * rs_norm) * cph * sa + (b_out * rs_norm) * sph * nb).astype(np.float32)
        col = cv2.remap(rf, xs_n[:, None], ys_n[:, None], cv2.INTER_LINEAR, borderValue=(0, 0, 0, 0))[:, 0, :]
        cols.append(col)

    arc_tile = np.stack(cols, axis=1)
    # Periodic 512px wide seamless ribbon: 4 overlapping mirrored tiles (step=128, ov=32 -> tile_w=160)
    W_phi = 512
    tile_w = 160
    ov = 32
    step = tile_w - ov  # 128 * 4 = 512 exact periodic wrap!
    tile_a = cv2.resize(arc_tile, (tile_w, H_r), interpolation=cv2.INTER_AREA).astype(np.float32)
    tile_b = tile_a[:, ::-1, :].copy()

    ribbon = np.zeros((H_r, W_phi, 4), dtype=np.float32)
    weight = np.zeros((H_r, W_phi, 1), dtype=np.float32)
    ramp = np.ones((1, tile_w, 1), dtype=np.float32)
    ramp[0, :ov, 0] = 0.5 - 0.5 * np.cos(np.linspace(0.0, math.pi, ov))
    ramp[0, -ov:, 0] = 0.5 + 0.5 * np.cos(np.linspace(0.0, math.pi, ov))

    for k, tl in enumerate([tile_a, tile_b, tile_a, tile_b]):
        x0 = k * step
        for dx in range(tile_w):
            tx = (x0 + dx) % W_phi
            w_v = ramp[0, dx, 0]
            ribbon[:, tx, :] += tl[:, dx, :] * w_v
            weight[:, tx, :] += w_v

    ribbon /= np.maximum(weight, 1e-6)
    # Crisp painted dark outlines on inner & outer borders + smooth 2px AA fade on extreme edge rows
    ribbon[2:4, :, :3] *= 0.42
    ribbon[-4:-2, :, :3] *= 0.42
    ribbon[0, :, 3] = 0.0
    ribbon[1, :, 3] = 128.0
    ribbon[2:-2, :, 3] = 255.0
    ribbon[-2, :, 3] = 128.0
    ribbon[-1, :, 3] = 0.0
    return np.clip(ribbon, 0, 255).astype(np.uint8)


def build_meridian_glow_strip() -> np.ndarray:
    """Soft twilight 3D planetary meridian glow ribbon (64x256 RGBA) deformed onto x = R cos(lat) cos(theta)."""
    W, H = 64, 256
    canvas = np.zeros((H, W, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    u = (xx / (W - 1)) * 2.0 - 1.0  # -1..+1 across meridian width
    v = (yy / (H - 1)) * 2.0 - 1.0  # -1..+1 pole to pole
    core = np.exp(-((u / 0.24) ** 2))
    aura = 0.62 * np.exp(-((u / 0.58) ** 2))
    pole_fade = np.clip(1.0 - (v ** 8), 0.0, 1.0)
    intensity = np.clip((core + aura) * pole_fade, 0.0, 1.0)
    intensity[intensity < 0.012] = 0.0
    canvas[..., 0] = 255
    canvas[..., 1] = 248
    canvas[..., 2] = 240
    canvas[..., 3] = np.clip(intensity * 248.0, 0, 255).astype(np.uint8)
    return canvas


def build_ground_shadow() -> np.ndarray:
    canvas = np.zeros((CANVAS_H, CANVAS_W, 4), dtype=np.uint8)
    yy, xx = np.mgrid[0:CANVAS_H, 0:CANVAS_W].astype(np.float32)
    r = np.sqrt(((xx - CENTER_X) / 242.0) ** 2 + ((yy - FLOOR_Y) / 33.0) ** 2)
    t = np.clip(1.0 - r, 0.0, 1.0)
    a = (t ** 1.85) * 148.0
    canvas[..., 0] = 15
    canvas[..., 1] = 17
    canvas[..., 2] = 27
    canvas[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    return canvas


def main() -> None:
    for old_png in PARTS_DIR.glob('*.png'):
        old_png.unlink()

    sun_img = np.array(Image.open(SUN_SRC).convert('RGBA'))
    moon_img = np.array(Image.open(MOON_SRC).convert('RGBA'))

    sun_main, sun_ul, sun_lr, sun_finial = classify_planet_parts(extract_components(sun_img), 'Sun')
    moon_main, moon_ul, moon_lr, moon_finial = classify_planet_parts(extract_components(moon_img), 'Moon')

    sun_dec = decompose_ring_and_sphere('sun', sun_img, sun_main['mask'])
    moon_dec = decompose_ring_and_sphere('moon', moon_img, moon_main['mask'])

    # Align BOTH hemispheres by their exact fitted spherical planetoid center -> (CENTER_X, CENTER_Y)!
    sdx = int(round(CENTER_X - sun_dec['scx']))
    sdy = int(round(CENTER_Y - sun_dec['scy']))
    mdx = int(round(CENTER_X - moon_dec['scx']))
    mdy = int(round(CENTER_Y - moon_dec['scy']))

    meta: dict[str, dict] = {}

    # Ground shadow + Atmospheric & Combat VFX
    meta['ground_shadow'] = crop_and_save('ground_shadow', build_ground_shadow())
    meta['sun_halo_glow'] = crop_and_save(
        'sun_halo_glow',
        build_soft_radial_glow(CENTER_X, CENTER_Y, 318.0, 312.0, (255, 224, 122), (255, 108, 24), 228.0),
    )
    meta['moon_halo_glow'] = crop_and_save(
        'moon_halo_glow',
        build_soft_radial_glow(CENTER_X, CENTER_Y, 318.0, 312.0, (214, 250, 255), (68, 162, 246), 224.0),
    )
    meta['terminator_sweep'] = crop_and_save('terminator_sweep', build_terminator_wave(CENTER_X, CENTER_Y, angle_deg=-40.0))
    meta['solar_arc_fx'] = crop_and_save('solar_arc_fx', build_solar_arc_fx())
    meta['lunar_ring_fx'] = crop_and_save('lunar_ring_fx', build_lunar_ring_fx())

    # --- SUN-LIT HEMISPHERE PARTS ---
    meta['sun_ring_back_ur'] = crop_and_save('sun_ring_back_ur', place_rgba_shifted(sun_dec['ring_back_ur'], sdx, sdy))
    meta['sun_ring_back_ll'] = crop_and_save('sun_ring_back_ll', place_rgba_shifted(sun_dec['ring_back_ll'], sdx, sdy))
    meta['sun_planet_sphere'] = crop_and_save('sun_planet_sphere', place_rgba_shifted(sun_dec['sphere'], sdx, sdy))
    meta['sun_fissure_glow'] = crop_and_save('sun_fissure_glow', place_rgba_shifted(sun_dec['fissure'], sdx, sdy))
    meta['sun_ring_front'] = crop_and_save('sun_ring_front', place_rgba_shifted(sun_dec['ring_front'], sdx, sdy))
    meta['sun_sat_ul'] = crop_and_save('sun_sat_ul', place_mask_shifted(sun_img, sun_ul['mask'], sdx, sdy))
    meta['sun_sat_lr'] = crop_and_save('sun_sat_lr', place_mask_shifted(sun_img, sun_lr['mask'], sdx, sdy))
    meta['sun_finial'] = crop_and_save('sun_finial', place_mask_shifted(sun_img, sun_finial['mask'], sdx, sdy))

    # --- MOON-LIT HEMISPHERE PARTS ---
    meta['moon_ring_back_ur'] = crop_and_save('moon_ring_back_ur', place_rgba_shifted(moon_dec['ring_back_ur'], mdx, mdy))
    meta['moon_ring_back_ll'] = crop_and_save('moon_ring_back_ll', place_rgba_shifted(moon_dec['ring_back_ll'], mdx, mdy))
    meta['moon_planet_sphere'] = crop_and_save('moon_planet_sphere', place_rgba_shifted(moon_dec['sphere'], mdx, mdy))
    meta['moon_fissure_glow'] = crop_and_save('moon_fissure_glow', place_rgba_shifted(moon_dec['fissure'], mdx, mdy))
    meta['moon_ring_front'] = crop_and_save('moon_ring_front', place_rgba_shifted(moon_dec['ring_front'], mdx, mdy))
    meta['moon_sat_ul'] = crop_and_save('moon_sat_ul', place_mask_shifted(moon_img, moon_ul['mask'], mdx, mdy))
    meta['moon_sat_lr'] = crop_and_save('moon_sat_lr', place_mask_shifted(moon_img, moon_lr['mask'], mdx, mdy))
    meta['moon_finial'] = crop_and_save('moon_finial', place_mask_shifted(moon_img, moon_finial['mask'], mdx, mdy))

    # --- V3 3D 180-DEGREE TURN RIBBONS (Direct full-frame PNGs, UV-mapped on polar 3D meshes!) ---
    sun_rf_c = place_rgba_shifted(sun_dec['ring_front'], sdx, sdy)
    sun_rbu_c = place_rgba_shifted(sun_dec['ring_back_ur'], sdx, sdy)
    sun_rbl_c = place_rgba_shifted(sun_dec['ring_back_ll'], sdx, sdy)
    moon_rf_c = place_rgba_shifted(moon_dec['ring_front'], mdx, mdy)
    moon_rbu_c = place_rgba_shifted(moon_dec['ring_back_ur'], mdx, mdy)
    moon_rbl_c = place_rgba_shifted(moon_dec['ring_back_ll'], mdx, mdy)

    sun_rib = build_clean_ring_ribbon_360('sun', sun_rf_c, sun_rbu_c, sun_rbl_c)
    moon_rib = build_clean_ring_ribbon_360('moon', moon_rf_c, moon_rbu_c, moon_rbl_c)
    mer_rib = build_meridian_glow_strip()

    for rname, rarr in [('sun_ring_ribbon', sun_rib), ('moon_ring_ribbon', moon_rib), ('meridian_glow', mer_rib)]:
        Image.fromarray(rarr, 'RGBA').save(PARTS_DIR / f'{rname}.png')
        meta[rname] = {
            'name': rname,
            'x': 0,
            'y': 0,
            'w': int(rarr.shape[1]),
            'h': int(rarr.shape[0]),
            'cx': round(rarr.shape[1] * 0.5, 2),
            'cy': round(rarr.shape[0] * 0.5, 2),
        }

    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'Extracted {len(meta)} V2 Ringed Satellite Planetoid parts -> {PARTS_DIR}')
    for k, v in meta.items():
        print(f'  {k:20s} box=({v["x"]:4d},{v["y"]:4d}) {v["w"]:3d}x{v["h"]:3d} center=({v["cx"]:6.1f},{v["cy"]:6.1f})')


if __name__ == '__main__':
    main()
