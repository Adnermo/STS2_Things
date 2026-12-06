"""Extract clean segmented parts + full 360° 9-tooth bronze cogwheel + 2.5D zip-line trolley wheel
+ flexible curved fuse + amber stave crack overlay + pressurized seam-steam wisps + deck dust puffs
+ lineless Mega Crit matte-gouache explosion VFX for corsair_powderkeg_bot (火药桶工兵机 — V2 220px).

Works at full 815x874 source precision, saves crisp ~0.74x supersampled RGBA PNGs (~2.9x denser
than the ~210x222 Godot 1:1 display size) packing cleanly into a 1024x1024 POT atlas.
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
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_powderkeg_rgba.png'
PARTS = HERE / 'parts'
PARTS.mkdir(parents=True, exist_ok=True)

TEX_SCALE = 0.74  # ~2.87x-2.91x supersampled over 220px Godot 1:1 target, packs cleanly into 1024x1024 POT!

COG_C = (488.0, 741.0)
TROLLEY_C = (269.0, 54.0)
TROLLEY_PLANE = (-3.0, 0.84, 1.0, 0.0, 0.0)


def defringe_white(rgba: np.ndarray, lum_thresh: float = 190.0, chroma_max: float = 42.0) -> np.ndarray:
    out = rgba.astype(np.float32).copy()
    al = out[..., 3]
    solid = al > 14
    bg = (~solid).astype(np.uint8)
    r1 = (cv2.dilate(bg, np.ones((3, 3), np.uint8)) > 0) & solid
    r2 = (cv2.dilate(r1.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & solid & (~r1)
    interior = solid & (~r1) & (~r2)
    h, w = al.shape
    for ring, strength in ((r1, 1.0), (r2, 0.60)):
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
                    if ring is r1 and lum > 224 and ch < 26:
                        out[y, x, 3] *= max(0.20, (252.0 - lum) / 30.0)
    out[out[..., 3] < 3, :] = 0
    return np.clip(out, 0, 255).astype(np.uint8)


def poly_mask(shape: tuple[int, int], pts: list[tuple[float, float]], feather: float = 0.0) -> np.ndarray:
    m = np.zeros(shape, dtype=np.uint8)
    arr = np.round(np.array(pts, dtype=np.float32)).astype(np.int32)
    cv2.fillPoly(m, [arr], 255)
    f = m.astype(np.float32) / 255.0
    if feather > 0.0:
        f = cv2.GaussianBlur(f, (0, 0), feather)
    return f


def keep_largest_cc(rgba: np.ndarray, thresh: int = 24, open_k: int = 0) -> np.ndarray:
    out = rgba.copy()
    m = (out[..., 3] > thresh).astype(np.uint8)
    if open_k > 0:
        m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((open_k, open_k), np.uint8))
    nc, lc, stc, _ = cv2.connectedComponentsWithStats(m)
    if nc > 1:
        best = 1 + int(np.argmax(stc[1:, cv2.CC_STAT_AREA]))
        dk = max(3, open_k + 2)
        keep = cv2.dilate((lc == best).astype(np.uint8), np.ones((dk, dk), np.uint8)) > 0
        out[~keep] = 0
    return out


def save_part(
    meta: dict,
    name: str,
    rgba: np.ndarray,
    origin_xy: tuple[float, float] = (0.0, 0.0),
    pad: int = 3,
    tex_scale: float = TEX_SCALE,
) -> None:
    a = rgba[..., 3]
    ys, xs = np.where(a > 2)
    assert len(xs) > 0, f'Part {name} is empty!'
    h, w = rgba.shape[:2]
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(w, int(xs.max()) + pad + 1)
    y1 = min(h, int(ys.max()) + pad + 1)
    crop = rgba[y0:y1, x0:x1].copy()
    crop[crop[..., 3] == 0, :3] = 0
    sw, sh = x1 - x0, y1 - y0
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


def main() -> None:
    raw = np.array(Image.open(SRC).convert('RGBA'))
    H, W = raw.shape[:2]
    assert (W, H) == (815, 874), f'Unexpected size: {(W, H)}'

    yy, xx = np.mgrid[0:H, 0:W]
    rf, gf, bf, af = [raw[..., k].astype(np.float32) for k in range(4)]
    chroma = np.max(raw[..., :3], axis=2).astype(np.float32) - np.min(raw[..., :3], axis=2).astype(np.float32)

    clean = raw.copy()
    # Clear tiny residual white speck in bottom cogwheel bore hole (around x=495..510, y=755..768)
    bore_speck = (xx >= 488) & (xx <= 515) & (yy >= 752) & (yy <= 772) & (rf > 205) & (chroma < 30)
    clean[bore_speck] = 0
    # Clear tiny white specks near trolley base notch
    tr_speck = (xx >= 210) & (xx <= 318) & (yy >= 78) & (yy <= 118) & (rf > 225) & (chroma < 24)
    clean[tr_speck] = 0
    clean = defringe_white(clean, lum_thresh=192.0, chroma_max=40.0)

    rc, gc, bc, ac = [clean[..., k].astype(np.float32) for k in range(4)]
    rng = np.random.default_rng(77)
    meta: dict = {}

    # ── 1. Ground Shadow (subtle flat gouache oval under skids & cogwheel) ─────────────────
    sh_w, sh_h = 680, 128
    sh_im = Image.new('RGBA', (sh_w, sh_h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh_im, 'RGBA')
    sd.ellipse([24, 18, sh_w - 24, sh_h - 18], fill=(18, 22, 30, 74))
    sd.ellipse([104, 34, sh_w - 104, sh_h - 32], fill=(14, 18, 26, 86))
    save_full_box(meta, 'ground_shadow', np.array(sh_im), 465.0 - sh_w / 2, 850.0 - sh_h / 2, tex_scale=0.34)

    # ── 2. Curved Dark-Slate Skids (`skid_front` left, `skid_back` right) ──────────────────
    is_slate = ((rc - bc) < 16) & ((gc - bc) < 16) & (rc < 145) & (ac > 20)

    # Left/front skid (`skid_front`, x=154..408, y=748..855) + 40px upward strut under-lap!
    sf_m = poly_mask((H, W), [
        (150, 790), (242, 790), (314, 756), (366, 760), (332, 818), (412, 822),
        (412, 860), (150, 860),
    ], feather=0.35)
    sf_m[(yy < 775) & (~is_slate)] = 0.0
    sf_rgba = clean.copy()
    sf_rgba[..., 3] = np.clip(ac * sf_m, 0, 255).astype(np.uint8)
    sfd = Image.fromarray(sf_rgba, 'RGBA')
    sfdd = ImageDraw.Draw(sfd, 'RGBA')
    # Extend upward strut safely behind barrel bottom
    sfdd.polygon([(318, 768), (338, 720), (376, 722), (358, 768)], fill=(54, 58, 66, 255))
    sfdd.polygon([(318, 768), (338, 720), (350, 721), (332, 768)], fill=(78, 84, 94, 255))
    sf_out = np.array(sfd, dtype=np.uint8)
    oa = sf_rgba[..., 3:4].astype(np.float32) / 255.0
    sf_out[..., :3] = np.clip(sf_out[..., :3] * (1 - oa) + sf_rgba[..., :3] * oa, 0, 255).astype(np.uint8)
    sf_out[..., 3] = np.maximum(sf_out[..., 3], sf_rgba[..., 3])
    save_part(meta, 'skid_front', keep_largest_cc(sf_out))

    # Right/back skid (`skid_back`, x=582..810, y=710..868) + 40px upward strut under-lap!
    sb_m = poly_mask((H, W), [
        (606, 722), (664, 710), (702, 812), (812, 796), (812, 872), (582, 872), (582, 824), (656, 820),
    ], feather=0.35)
    sb_m[(yy < 742) & (~is_slate)] = 0.0
    sb_rgba = clean.copy()
    sb_rgba[..., 3] = np.clip(ac * sb_m, 0, 255).astype(np.uint8)
    sbd = Image.fromarray(sb_rgba, 'RGBA')
    sbdd = ImageDraw.Draw(sbd, 'RGBA')
    sbdd.polygon([(606, 732), (594, 684), (636, 680), (650, 726)], fill=(48, 52, 60, 255))
    sbdd.polygon([(616, 730), (604, 683), (620, 682), (632, 728)], fill=(72, 77, 86, 255))
    sb_out = np.array(sbd, dtype=np.uint8)
    oa_b = sb_rgba[..., 3:4].astype(np.float32) / 255.0
    sb_out[..., :3] = np.clip(sb_out[..., :3] * (1 - oa_b) + sb_rgba[..., :3] * oa_b, 0, 255).astype(np.uint8)
    sb_out[..., 3] = np.maximum(sb_out[..., 3], sb_rgba[..., 3])
    save_part(meta, 'skid_back', keep_largest_cc(sb_out))

    # ── 3. Full 360° 9-Tooth Bronze Cogwheel (`cogwheel` — true spinning wheel!) ───────────
    # Source bottom 5 teeth have EXACT 40.0° spacing (9 teeth around 360°!), center (488, 741), R_out=115!
    chalf = 124
    csize = chalf * 2
    cc = float(chalf)
    cog_im = Image.new('RGBA', (csize, csize), (0, 0, 0, 0))
    cgd = ImageDraw.Draw(cog_im, 'RGBA')
    n_teeth = 9
    r_out = 114.0
    r_root = 83.5
    r_bore = 34.0
    r_bore_rim = 48.0
    base_phase = 87.5  # aligns bottom tooth dead-on source bottom tooth (492, 855)!

    def gear_poly(cx_p, cy_p, ro, rr, phase_deg):
        pts = []
        step = 360.0 / n_teeth
        for k in range(n_teeth):
            a_mid = phase_deg + k * step
            for da, rad in ((-14.5, rr), (-8.8, ro), (8.8, ro), (14.5, rr)):
                th = math.radians(a_mid + da)
                pts.append((cx_p + math.cos(th) * rad, cy_p + math.sin(th) * rad))
        return pts

    # Slight back 3D depth extrusion (dark shadowed bronze matching source left bevel)
    cgd.polygon(gear_poly(cc - 7.0, cc - 3.0, r_out - 1.5, r_root - 1.5, base_phase), fill=(86, 62, 28, 255))
    # Main front bronze gear face (exact sampled bronze palette!)
    cgd.polygon(gear_poly(cc, cc, r_out, r_root, base_phase), fill=(122, 92, 46, 255))
    # Crisp flat-gouache chamfer highlights on tooth tips & alternating bevel facets
    for k in range(n_teeth):
        a_mid = base_phase + k * (360.0 / n_teeth)
        t0 = math.radians(a_mid - 11.5)
        t1 = math.radians(a_mid - 7.5)
        t2 = math.radians(a_mid + 2.0)
        t3 = math.radians(a_mid - 2.0)
        hi_col = (158, 122, 62, 240) if k % 2 == 0 else (142, 108, 54, 230)
        cgd.polygon([
            (cc + math.cos(t0) * (r_root - 2), cc + math.sin(t0) * (r_root - 2)),
            (cc + math.cos(t1) * (r_out - 2),  cc + math.sin(t1) * (r_out - 2)),
            (cc + math.cos(t2) * (r_out - 2),  cc + math.sin(t2) * (r_out - 2)),
            (cc + math.cos(t3) * (r_root - 2), cc + math.sin(t3) * (r_root - 2)),
        ], fill=hi_col)
        # Tiny dark rivet dimple on web ring every 3rd tooth for unmistakable spin read
        if k % 3 == 0:
            tr = math.radians(a_mid)
            rx_p, ry_p = cc + math.cos(tr) * 63.0, cc + math.sin(tr) * 63.0
            cgd.ellipse([rx_p - 4.5, ry_p - 4.5, rx_p + 4.5, ry_p + 4.5], fill=(74, 54, 24, 225))
    # Inner chamfered collar around hollow center axle bore
    cgd.ellipse([cc - r_bore_rim, cc - r_bore_rim, cc + r_bore_rim, cc + r_bore_rim], fill=(92, 68, 32, 255))
    cgd.ellipse([cc - r_bore - 3, cc - r_bore - 3, cc + r_bore + 3, cc + r_bore + 3], fill=(64, 44, 18, 255))
    cog_arr = np.array(cog_im, dtype=np.uint8)
    cy_g, cx_g = np.mgrid[0:csize, 0:csize]
    # Punch crisp transparent hollow center bore matching source artwork!
    bore_dist = np.hypot(cx_g - cc, cy_g - cc)
    cog_arr[bore_dist <= r_bore] = 0
    # Add subtle hand-painted matte-gouache grain
    g_cog = cv2.GaussianBlur(rng.normal(0.0, 5.0, (csize, csize)).astype(np.float32), (5, 5), 1.4)
    solid_c = cog_arr[..., 3] > 0
    for ch in range(3):
        cog_arr[..., ch] = np.where(solid_c, np.clip(cog_arr[..., ch].astype(np.float32) + g_cog, 0, 255), 0).astype(np.uint8)
    save_full_box(meta, 'cogwheel', cog_arr, COG_C[0] - chalf, COG_C[1] - chalf, tex_scale=0.75)

    # ── 4. Top-Left Brass Zip-Line Trolley (`trolley_hook_tip`, `trolley_wheel_groove`,
    #       `trolley_wheel` spinning circular inside 2.5D plane, `trolley_bracket`) ──────────
    # 4a. `trolley_hook_tip` (curved hook on right side of trolley wheel, x=298..342, y=14..68)
    hk_m = poly_mask((H, W), [
        (294, 34), (308, 12), (344, 14), (346, 66), (300, 68), (294, 56),
    ], feather=0.35)
    hk_rgba = clean.copy()
    hk_rgba[..., 3] = np.clip(ac * hk_m, 0, 255).astype(np.uint8)
    save_part(meta, 'trolley_hook_tip', keep_largest_cc(hk_rgba), tex_scale=0.76)

    # 4b. `trolley_wheel_groove` (rear left grooved flange thickness rim behind spinning front disc)
    gr_m = poly_mask((H, W), [
        (206, 10), (262, 10), (262, 96), (206, 96),
    ], feather=0.35)
    gr_rgba = clean.copy()
    gr_rgba[..., 3] = np.clip(ac * gr_m, 0, 255).astype(np.uint8)
    # Also retain tiny dark brass rear bracket stub (x=226..254, y=82..116)
    save_part(meta, 'trolley_wheel_groove', keep_largest_cc(gr_rgba), tex_scale=0.76)

    # 4c. `trolley_wheel` (un-foreshortened circular brass sheave centered at TROLLEY_C = (269, 54)!)
    # Painted in exact sampled source brass palette with subtle radial spoke recesses & rivets so
    # 360°/loop rotation in `zipline_slide` reads cleanly and authentically!
    thalf = 48
    tsize = thalf * 2
    tc = float(thalf)
    tw_im = Image.new('RGBA', (tsize, tsize), (0, 0, 0, 0))
    twd = ImageDraw.Draw(tw_im, 'RGBA')
    twd.ellipse([tc - 43, tc - 43, tc + 43, tc + 43], fill=(124, 95, 48, 255))
    twd.ellipse([tc - 40, tc - 40, tc + 40, tc + 40], fill=(166, 132, 70, 255))
    twd.ellipse([tc - 34, tc - 34, tc + 34, tc + 34], fill=(138, 106, 54, 255))
    # 4 subtle machined brass spoke notches / lightening holes for clear high-speed spin read!
    for k in range(4):
        ang = math.radians(k * 90.0 + 25.0)
        hx = tc + math.cos(ang) * 20.5
        hy = tc + math.sin(ang) * 20.5
        twd.ellipse([hx - 7.5, hy - 7.5, hx + 7.5, hy + 7.5], fill=(96, 72, 34, 235))
        twd.ellipse([hx - 5.5, hy - 5.5, hx + 5.5, hy + 5.5], fill=(112, 84, 42, 220))
        # Subtle brass highlight arc opposite hole
        ang2 = ang + math.radians(45.0)
        rx_p = tc + math.cos(ang2) * 25.0
        ry_p = tc + math.sin(ang2) * 25.0
        twd.ellipse([rx_p - 3.5, ry_p - 3.5, rx_p + 3.5, ry_p + 3.5], fill=(198, 162, 92, 235))
    # Inner chamfered axle collar
    twd.ellipse([tc - 12, tc - 12, tc + 12, tc + 12], fill=(162, 128, 68, 255))
    tw_arr = np.array(tw_im, dtype=np.uint8)
    g_tw = cv2.GaussianBlur(rng.normal(0.0, 4.0, (tsize, tsize)).astype(np.float32), (3, 3), 1.0)
    stw = tw_arr[..., 3] > 0
    for ch in range(3):
        tw_arr[..., ch] = np.where(stw, np.clip(tw_arr[..., ch].astype(np.float32) + g_tw, 0, 255), 0).astype(np.uint8)
    save_full_box(meta, 'trolley_wheel', tw_arr, TROLLEY_C[0] - thalf, TROLLEY_C[1] - thalf, tex_scale=0.78)

    # 4d. `trolley_bracket` (upright tapered brass A-frame + axle pin stud sitting in front of wheel!)
    br_m = poly_mask((H, W), [
        (256, 44), (274, 34), (294, 42), (316, 126), (306, 136), (266, 149), (251, 144),
        (250, 133), (257, 130), (254, 60),
    ], feather=0.35)
    # Include rear left stub leg base (x=229..252, y=82..114) slightly behind bracket or keep clean A-frame
    br_rgba = clean.copy()
    br_rgba[..., 3] = np.clip(ac * br_m, 0, 255).astype(np.uint8)
    save_part(meta, 'trolley_bracket', keep_largest_cc(br_rgba), tex_scale=0.76)

    # ── 5. Flexible Curved Fuse Rope (`fuse_rope`) + 5-Point Spark Star (`core` + `rays`) ──
    # Fuse spark star centered at (56.5, 130.0) — cleanly de-fringed & painted crisp 2-tone lineless gouache!
    def star5_pts(cx_s, cy_s, ro, ri, phase_deg=-90.0):
        pts = []
        # Match exact slightly hand-drawn whimsical Mega Crit star angles from zoom_top.png
        offsets = [0.0, 3.0, -4.0, 2.0, -3.0]
        r_var = [1.02, 0.96, 1.04, 0.98, 1.08]
        for i in range(5):
            a_out = math.radians(phase_deg + i * 72.0 + offsets[i])
            a_in = math.radians(phase_deg + i * 72.0 + 36.0)
            pts.append((cx_s + math.cos(a_out) * ro * r_var[i], cy_s + math.sin(a_out) * ro * r_var[i]))
            pts.append((cx_s + math.cos(a_in) * ri, cy_s + math.sin(a_in) * ri))
        return pts

    # `fuse_spark_rays`: outer golden-orange 5-point gouache star + tiny orbiting sputter diamond chips
    sw_s = 128
    sc_s = sw_s / 2.0
    rays_im = Image.new('RGBA', (sw_s, sw_s), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rays_im, 'RGBA')
    rd.polygon(star5_pts(sc_s, sc_s, 48.0, 20.5, -88.0), fill=(238, 146, 36, 255))
    rd.polygon(star5_pts(sc_s, sc_s, 41.0, 17.5, -88.0), fill=(252, 186, 62, 255))
    # 3 crisp floating diamond spark specks for extra energetic sputter!
    for ang_d, dist_d, sz_d in ((-42, 54, 5.5), (146, 52, 4.8), (64, 53, 4.5)):
        th = math.radians(ang_d)
        px, py = sc_s + math.cos(th) * dist_d, sc_s + math.sin(th) * dist_d
        rd.polygon([(px, py - sz_d), (px + sz_d * 0.7, py), (px, py + sz_d), (px - sz_d * 0.7, py)],
                   fill=(255, 212, 82, 235))
    save_full_box(meta, 'fuse_spark_rays', np.array(rays_im), 56.5 - sc_s, 130.0 - sc_s, tex_scale=0.75)

    # `fuse_spark_core`: hot pale-yellow/cream inner 5-point star (counter-rotates & pops!)
    core_im = Image.new('RGBA', (84, 84), (0, 0, 0, 0))
    cd = ImageDraw.Draw(core_im, 'RGBA')
    cd.polygon(star5_pts(42.0, 42.0, 29.0, 12.5, -88.0), fill=(255, 224, 108, 255))
    cd.polygon(star5_pts(42.0, 42.0, 18.0, 9.5, -88.0), fill=(255, 250, 204, 255))
    save_full_box(meta, 'fuse_spark_core', np.array(core_im), 56.5 - 42.0, 130.0 - 42.0, tex_scale=0.75)

    # `fuse_rope`: clean curved braided hemp fuse extending into spark tip (x=58) and lid grommet (y=156)
    fuse_poly = [
        (60, 122), (88, 129), (112, 124), (132, 92), (162, 74), (192, 80),
        (216, 104), (236, 138), (238, 156), (220, 158), (206, 122),
        (184, 100), (160, 96), (138, 118), (116, 148), (86, 156), (60, 148),
    ]
    m_fuse = poly_mask((H, W), fuse_poly, feather=0.4)
    # Trim bright orange/yellow spark star border pixels around x < 84 and dark barrel grommet at y > 146
    is_spark_col = (rc > 195) & ((rc - bc) > 78) & (xx < 88)
    is_barrel_brown = (rc < 152) & (gc < 100) & (bc < 70) & (yy > 114) & (xx > 165)
    m_fuse[is_spark_col] = 0.0
    m_fuse[is_barrel_brown & (yy > 120) & (xx < 208)] = 0.0
    m_fuse[(yy > 144) & (rc < 118) & (bc < 94)] = 0.0
    fuse_rgba = clean.copy()
    fuse_rgba[..., 3] = np.clip(ac * m_fuse, 0, 255).astype(np.uint8)
    # Extend fuse left tip cleanly under spark star center (56, 132) & right stem into grommet (229, 154)
    fd = Image.fromarray(fuse_rgba, 'RGBA')
    fdd = ImageDraw.Draw(fd, 'RGBA')
    fdd.line([(56, 132), (88, 141)], fill=(156, 134, 96, 255), width=13)
    fdd.line([(222, 138), (229, 155)], fill=(152, 130, 94, 255), width=12)
    fuse_out = np.array(fd, dtype=np.uint8)
    of_a = fuse_rgba[..., 3:4].astype(np.float32) / 255.0
    fuse_out[..., :3] = np.clip(fuse_out[..., :3] * (1 - of_a) + fuse_rgba[..., :3] * of_a, 0, 255).astype(np.uint8)
    fuse_out[..., 3] = np.maximum(fuse_out[..., 3], fuse_rgba[..., 3])
    save_part(meta, 'fuse_rope', keep_largest_cc(fuse_out), tex_scale=0.76)

    # ── 6. Optic Eye Lens (`eye_lens`) + Faceted Amber Glow (`eye_glow`) ───────────────────
    ecx, ecy = 242.4, 303.2
    eye_rn = np.hypot((xx - ecx) / 23.0, (yy - ecy) / 30.0)
    eye_m = cv2.GaussianBlur((eye_rn <= 1.0).astype(np.float32), (3, 3), 0.45)
    eye_rgba = clean.copy()
    eye_rgba[..., 3] = np.clip(ac * eye_m, 0, 255).astype(np.uint8)
    save_part(meta, 'eye_lens', eye_rgba, tex_scale=0.78)

    eg_im = Image.new('RGBA', (130, 146), (0, 0, 0, 0))
    egd = ImageDraw.Draw(eg_im, 'RGBA')
    egx, egy = 65.0, 73.0
    pts_e1 = [(egx + math.cos(math.radians(i * 45)) * 54, egy + math.sin(math.radians(i * 45)) * 62) for i in range(8)]
    pts_e2 = [(egx + math.cos(math.radians(i * 45 + 22)) * 34, egy + math.sin(math.radians(i * 45 + 22)) * 40) for i in range(8)]
    egd.polygon(pts_e1, fill=(255, 168, 46, 84))
    egd.polygon(pts_e2, fill=(255, 224, 128, 168))
    save_full_box(meta, 'eye_glow', np.array(eg_im), ecx - egx, ecy - egy, tex_scale=0.55)

    # ── 7. Glowing Amber-Orange Stave Crack Overlay (`crack_glow` — additive!) ─────────────
    # Extracted straight from every glowing orange fissure on the walnut barrel!
    crack_det = (
        (ac > 128)
        & (rc > 195) & (gf > 82) & (gf < 192) & (bf < 110) & ((rc - bf) > 105)
        & (yy > 74) & (yy < 746) & (xx > 165) & (xx < 610)
        & (np.hypot(xx - ecx, yy - ecy) > 52)
    )
    # Also pick up the warm amber rim right on top lid hairline & lower bottom seam
    lid_crack = (xx >= 440) & (xx <= 506) & (yy >= 80) & (yy <= 122) & (rc > 168) & ((rc - bf) > 95)
    bot_crack = (xx >= 420) & (xx <= 452) & (yy >= 668) & (yy <= 738) & (rc > 168) & ((rc - bf) > 95)
    crack_bin = (crack_det | lid_crack | bot_crack).astype(np.uint8)
    # 3-tier crisp stepped lineless gouache glow (zero blurry Gaussian neon!)
    c_core = cv2.dilate(crack_bin, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    c_mid = cv2.dilate(crack_bin, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11)))
    c_out = cv2.dilate(crack_bin, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (21, 21)))
    cg_rgba = np.zeros((H, W, 4), dtype=np.uint8)
    cg_rgba[c_out > 0] = (255, 76, 12, 86)
    cg_rgba[c_mid > 0] = (255, 158, 30, 210)
    cg_rgba[c_core > 0] = (255, 246, 162, 255)
    cg_rgba[..., 3] = np.clip(cv2.GaussianBlur(cg_rgba[..., 3].astype(np.float32), (3, 3), 0.65), 0, 255).astype(np.uint8)
    save_part(meta, 'crack_glow', cg_rgba, tex_scale=0.56)

    # ── 8. Walnut Barrel Body (`barrel_body`) cleanly segmented & inpainted under top parts ─
    # Exclude skids, cogwheel, trolley above barrel rim, fuse above barrel lid & spark star
    bar_rgba = clean.copy()
    # Cut bottom contour following the walnut barrel lower stave rim cleanly
    bar_bottom_poly = [
        (0, 740), (190, 740), (242, 742), (318, 766), (402, 774), (484, 770),
        (586, 746), (674, 710), (748, 672), (815, 650), (815, 874), (0, 874),
    ]
    bar_cut_bot = poly_mask((H, W), bar_bottom_poly) > 0.5
    bar_rgba[bar_cut_bot] = 0
    # Cut top above the barrel upper rim (remove spark, floating fuse, trolley wheel & hook)
    bar_top_cut_poly = [
        (0, 0), (815, 0), (815, 64), (584, 58), (464, 60), (312, 86),
        (248, 100), (198, 120), (144, 150), (105, 200), (0, 200),
    ]
    bar_cut_top = poly_mask((H, W), bar_top_cut_poly) > 0.5
    bar_rgba[bar_cut_top] = 0
    # Cleanly backfill the dark walnut lid under trolley bracket base (x=226..316, y=82..148)
    # and under fuse rope entrance (x=196..238, y=104..152) with authentic lid wood planks!
    bd_im = Image.fromarray(bar_rgba, 'RGBA')
    bdd = ImageDraw.Draw(bd_im, 'RGBA')
    # Lid recess behind fuse stem entering lid
    bdd.polygon([(190, 122), (246, 108), (248, 148), (190, 150)], fill=(122, 92, 54, 255))
    # Lid surface behind trolley bracket base
    bdd.polygon([(248, 102), (316, 88), (322, 138), (252, 148)], fill=(134, 102, 62, 255))
    # Keep dark iron fuse grommet sitting crisp on lid at (228, 154)
    bdd.ellipse([212, 145, 245, 163], fill=(56, 62, 66, 255))
    bdd.ellipse([217, 148, 240, 158], fill=(34, 38, 42, 255))
    # Subtle dark bevel under eye_lens so any eye pulse never leaves a gap
    bdd.ellipse([ecx - 22, ecy - 29, ecx + 22, ecy + 29], fill=(42, 34, 28, 255))
    bar_final = np.array(bd_im, dtype=np.uint8)
    # Restore untouched original barrel pixels everywhere outside occluded bracket/fuse/eye spots!
    occ_br = br_m > 0.25
    occ_fs = (m_fuse > 0.25) & (yy < 149)
    occ_ey = eye_rn < 0.90
    occ_gr = (gr_m > 0.25) & (yy < 118)
    keep_bar = (bar_rgba[..., 3] > 20) & (~occ_br) & (~occ_fs) & (~occ_ey) & (~occ_gr)
    bar_final[keep_bar] = bar_rgba[keep_bar]
    bar_final[bar_cut_top | bar_cut_bot] = 0
    # Drop any isolated tiny specks
    bar_final = keep_largest_cc(bar_final, thresh=20, open_k=3)
    save_part(meta, 'barrel_body', bar_final)

    # ── 9. Lineless Mega Crit Matte-Gouache Explosion & Slide VFX ──────────────────────────
    # Barrel visual center in source coords: (455, 435)
    BX, BY = 455.0, 435.0

    # 9a. `boom_flash`: V3 expanding lineless gouache detonation core puff (NO clipart yellow star!)
    # Layered multi-puff warm amber / incandescent cream angular gouache blast core + dark ember chips
    fw = 460
    fc = fw / 2.0
    fl_im = Image.new('RGBA', (fw, fw), (0, 0, 0, 0))
    fld = ImageDraw.Draw(fl_im, 'RGBA')

    def _draw_gouache_lobes(draw_obj, cx_l, cy_l, lobes_list, col, rad_mul=1.0, sh_y=0.0, jitter_idx=0):
        for lx, ly, lr, n_sides, ph in lobes_list:
            pts = []
            for i in range(n_sides):
                ang = math.radians(ph + i * 360.0 / n_sides)
                rj = lr * rad_mul * (1.0 + 0.11 * math.sin(i * 2.3 + jitter_idx))
                pts.append((cx_l + lx * rad_mul + math.cos(ang) * rj, cy_l + ly * rad_mul + sh_y + math.sin(ang) * rj))
            draw_obj.polygon(pts, fill=col)

    core_lobes = [
        (0, 0, 108, 8, 12), (-78, -26, 72, 7, 25), (82, -18, 74, 7, -14),
        (-36, -74, 68, 7, 8), (48, -68, 66, 7, 30), (-64, 54, 66, 7, 19),
        (68, 52, 68, 7, -10), (0, 74, 66, 7, 4),
    ]
    # Scorched burnt-amber outer blast billows -> bright golden-amber -> incandescent cream core
    _draw_gouache_lobes(fld, fc, fc, core_lobes, (218, 88, 26, 236), 1.06, 4.0, 0)
    _draw_gouache_lobes(fld, fc, fc, core_lobes, (248, 162, 46, 248), 0.86, -2.0, 1)
    _draw_gouache_lobes(fld, fc, fc, core_lobes[:6], (255, 224, 118, 252), 0.64, -6.0, 2)
    _draw_gouache_lobes(fld, fc, fc, [(0, -4, 66, 7, 15), (-32, -16, 42, 6, 4), (36, -12, 40, 6, 22)], (255, 246, 206, 255), 0.92, -6.0, 3)
    # Scattered small angular charcoal & ember flecks bursting around the rim
    for ang_e, dist_e, sz_e, col_e in (
        (-142, 186, 15, (64, 52, 48, 225)), (-38, 192, 14, (242, 134, 34, 235)),
        (28, 184, 13, (56, 48, 46, 220)), (152, 180, 14, (248, 174, 54, 230)),
        (-86, 178, 12, (238, 112, 28, 230)), (96, 176, 13, (68, 56, 52, 218)),
    ):
        th = math.radians(ang_e)
        ex, ey = fc + math.cos(th) * dist_e, fc + math.sin(th) * dist_e
        epts = [(ex + math.cos(math.radians(i * 72 + ang_e)) * sz_e * (1.1 if i % 2 == 0 else 0.72),
                 ey + math.sin(math.radians(i * 72 + ang_e)) * sz_e * (1.1 if i % 2 == 0 else 0.72)) for i in range(5)]
        fld.polygon(epts, fill=col_e)
    save_full_box(meta, 'boom_flash', np.array(fl_im), BX - fc, BY - fc, tex_scale=0.45)

    # 9b. `boom_fire_a` (outer chunky charcoal-soot & scorched vermilion angular gouache blast cloud!)
    def make_fire_cloud(name: str, sz: int, lobes, colors, scale_t: float):
        im = Image.new('RGBA', (sz, sz), (0, 0, 0, 0))
        d = ImageDraw.Draw(im, 'RGBA')
        c = sz / 2.0
        for layer_idx, (col, rad_mul, sh_y) in enumerate(colors):
            _draw_gouache_lobes(d, c, c, lobes, col, rad_mul, sh_y, layer_idx)
        save_full_box(meta, name, np.array(im), BX - c, BY - c, tex_scale=scale_t)

    lobes_a = [
        (0, 0, 118, 9, 10), (-98, -32, 82, 7, 22), (96, -24, 86, 7, -14),
        (-54, -92, 76, 7, 5), (56, -88, 74, 7, 31), (-86, 62, 74, 7, 18),
        (82, 68, 78, 7, -9), (0, 86, 80, 7, 0),
    ]
    make_fire_cloud(
        'boom_fire_a', 450, lobes_a,
        [
            ((52, 44, 46, 238), 1.08, 10.0),
            ((154, 42, 26, 250), 0.98, 4.0),
            ((216, 78, 24, 255), 0.82, -3.0),
            ((246, 142, 34, 255), 0.58, -10.0),
        ],
        0.46,
    )

    lobes_b = [
        (0, -10, 96, 8, 0), (-74, -54, 68, 7, 15), (78, -46, 66, 7, -20),
        (-62, 46, 64, 7, 28), (64, 42, 68, 7, -12), (4, -84, 64, 7, 8),
    ]
    make_fire_cloud(
        'boom_fire_b', 380, lobes_b,
        [
            ((66, 52, 50, 224), 1.06, 8.0),
            ((208, 66, 24, 248), 0.98, 2.0),
            ((246, 136, 34, 255), 0.78, -4.0),
            ((255, 206, 78, 255), 0.52, -8.0),
        ],
        0.46,
    )

    # 9c. `boom_smoke_skull`: stylized dusty grey-cream angular gouache smoke cloud with subtle
    #     skull hollow silhouette echoing the powderkeg's own bone-cream skull glyph!
    sk_sz = 420
    sk_c = sk_sz / 2.0
    sm_im = Image.new('RGBA', (sk_sz, sk_sz), (0, 0, 0, 0))
    smd = ImageDraw.Draw(sm_im, 'RGBA')
    # Outer cool dusty slate-grey faceted mushroom puffs
    skull_lobes = [
        (0, -28, 118, 9, 12), (-96, -18, 74, 7, 24), (96, -16, 74, 7, -18),
        (-56, -98, 72, 7, 6), (56, -96, 70, 7, -10), (0, -116, 68, 7, 18),
        (-62, 64, 64, 7, 20), (62, 64, 62, 7, -16), (0, 92, 68, 7, 0),
    ]
    for lx, ly, lr, ns, ph in skull_lobes:
        pts = [(sk_c + lx + math.cos(math.radians(ph + i * 360 / ns)) * lr,
                sk_c + ly + math.sin(math.radians(ph + i * 360 / ns)) * lr) for i in range(ns)]
        smd.polygon(pts, fill=(96, 98, 104, 238))
    # Mid warm ash-grey gouache dome
    for lx, ly, lr, ns, ph in skull_lobes[:6]:
        pts = [(sk_c + lx * 0.84 + math.cos(math.radians(ph + i * 360 / ns)) * lr * 0.82,
                sk_c + ly * 0.84 - 8 + math.sin(math.radians(ph + i * 360 / ns)) * lr * 0.82) for i in range(ns)]
        smd.polygon(pts, fill=(148, 146, 140, 242))
    # Top-lit bone-cream cranium puff echo
    smd.polygon([
        (sk_c - 84, sk_c - 64), (sk_c - 44, sk_c - 122), (sk_c + 44, sk_c - 120),
        (sk_c + 86, sk_c - 60), (sk_c + 68, sk_c + 4), (sk_c + 44, sk_c + 48),
        (sk_c - 44, sk_c + 48), (sk_c - 68, sk_c + 4),
    ], fill=(198, 190, 172, 236))
    # Subtle recessed angular dark-smoke skull eyes, triangle nose & 3 jaw tooth notches!
    smd.polygon([(sk_c - 52, sk_c - 44), (sk_c - 16, sk_c - 34), (sk_c - 22, sk_c - 4), (sk_c - 54, sk_c - 12)], fill=(76, 76, 82, 210))
    smd.polygon([(sk_c + 52, sk_c - 44), (sk_c + 16, sk_c - 34), (sk_c + 22, sk_c - 4), (sk_c + 54, sk_c - 12)], fill=(76, 76, 82, 210))
    smd.polygon([(sk_c, sk_c - 10), (sk_c - 14, sk_c + 16), (sk_c + 14, sk_c + 16)], fill=(76, 76, 82, 200))
    for tx in (-22, 0, 22):
        smd.polygon([(sk_c + tx - 5, sk_c + 28), (sk_c + tx + 5, sk_c + 28), (sk_c + tx + 4, sk_c + 52), (sk_c + tx - 4, sk_c + 52)], fill=(86, 86, 92, 195))
    save_full_box(meta, 'boom_smoke_skull', np.array(sm_im), BX - sk_c, BY - sk_c - 40, tex_scale=0.48)

    # 9d. 4 tumbling walnut/iron-band stave splinters (`stave_shard_a/b/c/d`)
    def make_shard(name: str, w: int, h: int, draw_fn, cx_s: float, cy_s: float):
        im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        draw_fn(ImageDraw.Draw(im, 'RGBA'))
        save_full_box(meta, name, np.array(im), cx_s - w / 2, cy_s - h / 2, tex_scale=0.62)

    def _sh_a(d):
        # Walnut stave w/ dark-iron hoop strap & rivet
        d.polygon([(14, 8), (58, 14), (66, 134), (40, 166), (8, 144), (20, 62)], fill=(122, 82, 42, 255))
        d.polygon([(14, 8), (42, 12), (46, 134), (24, 152), (8, 144), (20, 62)], fill=(158, 112, 57, 255))
        d.polygon([(12, 54), (62, 58), (64, 86), (10, 82)], fill=(60, 62, 68, 255))
        d.polygon([(12, 54), (62, 58), (63, 66), (11, 62)], fill=(88, 92, 100, 255))
        d.ellipse([32, 66, 42, 76], fill=(116, 120, 128, 255))

    def _sh_b(d):
        # Walnut stave w/ crimson hazard stripe!
        d.polygon([(18, 10), (68, 4), (60, 126), (26, 158), (6, 118)], fill=(110, 74, 40, 255))
        d.polygon([(18, 10), (48, 7), (42, 126), (18, 144), (6, 118)], fill=(154, 108, 56, 255))
        d.polygon([(12, 42), (65, 26), (62, 62), (9, 78)], fill=(152, 54, 44, 255))
        d.polygon([(8, 92), (61, 76), (58, 106), (10, 120)], fill=(144, 48, 40, 255))

    def _sh_c(d):
        # Bent dark-iron hoop chunk + wood splinter
        d.polygon([(8, 30), (62, 10), (124, 18), (118, 48), (64, 42), (14, 58)], fill=(58, 60, 66, 255))
        d.polygon([(8, 30), (62, 10), (124, 18), (122, 28), (62, 21), (10, 40)], fill=(90, 94, 104, 255))
        d.ellipse([36, 28, 46, 38], fill=(122, 126, 134, 255))
        d.ellipse([88, 24, 98, 34], fill=(122, 126, 134, 255))

    def _sh_d(d):
        # Jagged charred walnut splinter
        d.polygon([(22, 6), (52, 26), (48, 126), (18, 148), (4, 106), (12, 42)], fill=(98, 66, 36, 255))
        d.polygon([(22, 6), (38, 18), (34, 116), (14, 132), (4, 106), (12, 42)], fill=(146, 104, 54, 255))
        d.polygon([(18, 118), (48, 110), (48, 126), (18, 148)], fill=(48, 34, 24, 255))

    make_shard('stave_shard_a', 76, 174, _sh_a, 340.0, 390.0)
    make_shard('stave_shard_b', 76, 166, _sh_b, 570.0, 390.0)
    make_shard('stave_shard_c', 132, 68, _sh_c, 450.0, 310.0)
    make_shard('stave_shard_d', 58, 156, _sh_d, 460.0, 520.0)

    # 9e. `slide_spark_a` / `slide_spark_b` (crisp fine golden pulley friction slivers for `zipline_slide`)
    for sname, pts_o, pts_i, co in (
        ('slide_spark_a', [(12, 20), (44, 12), (80, 19), (46, 27)], [(22, 20), (46, 15), (68, 19), (46, 23)], (255, 192, 48, 245)),
        ('slide_spark_b', [(14, 26), (40, 11), (68, 15), (44, 29)], [(24, 23), (42, 15), (58, 17), (42, 24)], (255, 154, 36, 240)),
    ):
        sim = Image.new('RGBA', (92, 40), (0, 0, 0, 0))
        sd2 = ImageDraw.Draw(sim, 'RGBA')
        sd2.polygon(pts_o, fill=co)
        sd2.polygon(pts_i, fill=(255, 248, 202, 255))
        save_full_box(meta, sname, np.array(sim), TROLLEY_C[0] - 46, TROLLEY_C[1] - 20, tex_scale=0.68)

    # 9f. V3 Upward-Curling Translucent Lid-Seam Steam Wisps (`crack_steam_a` top-lid seam, `crack_steam_b` upper-left lid crack!)
    # Slender, delicate, translucent Mega Crit matte-gouache vapor curls rising UPWARD from the top lid seams
    # (COMPLETELY replaces the horizontal opaque white rabbit-ear teardrops sticking out the sides!)
    def make_upward_steam_wisp(
        name: str,
        w: int,
        h: int,
        nozzle_xy: tuple[float, float],
        world_anchor: tuple[float, float],
        flip_x: bool = False,
    ) -> None:
        im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(im, 'RGBA')
        nx, ny = nozzle_xy

        def _p(dx: float, dy: float) -> tuple[float, float]:
            return (nx + (-dx if flip_x else dx), ny + dy)

        # Outer translucent cool smoky-ash S-curving vapor ribbon rising straight UP
        d.polygon([
            _p(-5, 0), _p(-10, -24), _p(-4, -56), _p(14, -92), _p(22, -126),
            _p(12, -162), _p(-4, -184), _p(14, -172), _p(34, -138), _p(32, -96),
            _p(16, -54), _p(10, -22), _p(6, 0),
        ], fill=(182, 182, 178, 146))
        # Mid soft warm-cream wispy inner curl
        d.polygon([
            _p(-3, -2), _p(-6, -26), _p(1, -58), _p(16, -94), _p(21, -126),
            _p(12, -152), _p(24, -128), _p(24, -92), _p(10, -54), _p(5, -24), _p(3, -2),
        ], fill=(228, 222, 206, 176))
        # Faint warm amber-cream hiss highlight strictly near the glowing lid seam base
        d.polygon([
            _p(-2, -1), _p(-3, -22), _p(3, -46), _p(7, -42), _p(4, -18), _p(2, -1),
        ], fill=(255, 224, 152, 184))
        # Two delicate detached translucent upper curl wisps drifting upward
        d.polygon([
            _p(-16, -164), _p(-24, -186), _p(-8, -206), _p(10, -198), _p(2, -178),
        ], fill=(196, 194, 188, 126))
        d.polygon([
            _p(22, -152), _p(36, -172), _p(46, -164), _p(34, -142),
        ], fill=(208, 204, 196, 114))
        arr = np.array(im, dtype=np.float32)
        # Gentle vertical transparency fade toward the curling tip + light painterly blur
        yy_s = np.linspace(0.0, 1.0, h, dtype=np.float32)[:, None]
        v_fade = np.clip(0.36 + 0.64 * (yy_s ** 0.55), 0.0, 1.0)
        arr[..., 3] = cv2.GaussianBlur(arr[..., 3] * v_fade, (5, 5), 1.05)
        arr[..., :3] = cv2.GaussianBlur(arr[..., :3], (3, 3), 0.6)
        out = np.clip(arr, 0, 255).astype(np.uint8)
        out[out[..., 3] < 4, :] = 0
        save_full_box(meta, name, out, world_anchor[0] - nx, world_anchor[1] - ny, tex_scale=0.56)

    # Vent cleanly UPWARD from actual glowing top-lid crack (468, 108) & front-left top lid seam (348, 104)!
    make_upward_steam_wisp('crack_steam_a', 112, 220, (46.0, 212.0), (468.0, 108.0), flip_x=False)
    make_upward_steam_wisp('crack_steam_b', 112, 220, (66.0, 212.0), (348.0, 104.0), flip_x=True)

    # 9g. NEW Twin Matte-Gouache Deck Landing Dust Puffs (`land_dust_l`, `land_dust_r`) for `zipline_land`!
    dl_w, dl_h = 188, 104
    dl_im = Image.new('RGBA', (dl_w, dl_h), (0, 0, 0, 0))
    dld = ImageDraw.Draw(dl_im, 'RGBA')
    dld.polygon([
        (178, 86), (146, 48), (102, 24), (56, 28), (18, 54), (10, 82), (48, 96), (136, 96),
    ], fill=(116, 108, 96, 218))
    dld.polygon([
        (162, 84), (130, 52), (90, 36), (52, 42), (28, 66), (56, 88), (132, 90),
    ], fill=(168, 158, 140, 232))
    dld.polygon([
        (134, 62), (96, 42), (62, 48), (48, 64), (86, 70), (124, 72),
    ], fill=(214, 204, 186, 226))
    save_full_box(meta, 'land_dust_l', np.array(dl_im), 240.0 - 172.0, 845.0 - 86.0, tex_scale=0.52)

    dr_w, dr_h = 188, 104
    dr_im = Image.new('RGBA', (dr_w, dr_h), (0, 0, 0, 0))
    drd = ImageDraw.Draw(dr_im, 'RGBA')
    drd.polygon([
        (10, 86), (44, 46), (90, 20), (138, 30), (174, 56), (180, 84), (138, 96), (48, 96),
    ], fill=(116, 108, 96, 218))
    drd.polygon([
        (26, 84), (58, 50), (100, 34), (140, 44), (160, 68), (128, 88), (54, 90),
    ], fill=(168, 158, 140, 232))
    drd.polygon([
        (54, 62), (92, 40), (128, 50), (140, 66), (100, 70), (62, 72),
    ], fill=(214, 204, 186, 226))
    save_full_box(meta, 'land_dust_r', np.array(dr_im), 700.0 - 16.0, 852.0 - 86.0, tex_scale=0.52)

    (PARTS / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')
    print(f'[corsair_powderkeg_bot] Extracted {len(meta)} parts into {PARTS}')
    for k, v in meta.items():
        print(f'  {k:22s}: src=({v["x"]:6.1f},{v["y"]:6.1f}) {v["w"]:5.1f}x{v["h"]:5.1f}  png={v["pw"]:3d}x{v["ph"]:3d}')


if __name__ == '__main__':
    main()
