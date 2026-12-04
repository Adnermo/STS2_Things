"""V3 Pixel-Exact Horological Part Extraction & Matte-Gouache Companion Parts for ThingsTimewarpPocketwatch.

Inputs (1024x1024 RGBA V2 chunky matte-gouache vanilla-STS2 artwork — ZERO AI regeneration!):
  - `source/timewarp_pocketwatch_hero_rgba.png`
  - `source/timewarp_pocketwatch_fx_rgba.png` (2x2 quadrant sheet)

Produces 13 clean modular parts in exact back-to-front V3 `ORDER`:
  1.  `gear_left`       : Complete 360-deg 8-tooth hollow antique-bronze cogwheel centered at (314, 610)
  2.  `gear_right`      : Complete 360-deg 8-tooth hollow antique-bronze cogwheel centered at (754, 441)
  3.  `chain`           : Chunky 6-link brass fob chain anchored at (654, 720) with behind-case lug underlap
  4.  `pendulum`        : Brass rod + crescent moon bob, rod extended 64px behind case so +/-76 deg never detaches
  5.  `winding_crown`   : Chunky brass knob + arched bow hoop, stem extended 38px behind bezel along +18 deg axis
  6.  `watch_case`      : Battered ochre-brass & dark-slate circular pocketwatch body + clean empty parchment dial
  7.  `hour_hand`       : Chunky charcoal spade hour hand (102px), pivoted dead-on (495, 495.5), pre-rotated +17.55 deg CW!
  8.  `minute_hand`     : Slender lancet minute hand (142px), pivoted dead-on (495, 495.5), pre-rotated +17.55 deg CW!
  9.  `second_hand`     : NEW V3 slender antique escapement second hand (154px + 34px teardrop tail + ochre pivot cap), +17.55 deg CW!
  10. `watch_lid`       : Open top-left oval hunter lid (NOW IN FRONT OF watch_case & hands!) cleanly carrying the real 3-knuckle hinge!
  11. `watch_lid_outer` : NEW V3 closed brass hunter-case lid dome, exact V2 matte-gouache palette, hinged seamlessly on (330, 338)!
  12. `fx_clock_ripple` : Hollow chipped ochre/indigo temporal shockwave ring dead-concentric on (495, 495.5)
  13. `fx_time_slash`   : Leftward C-curved 3-band indigo/ochre/ivory slash arc in front-left strike zone (230, 520)

Generates `parts/*.png`, `parts/meta.json`, `out/parts_audit.png`, and `out/parts_gallery.png`.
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
HERO_PATH = SRC_DIR / 'timewarp_pocketwatch_hero_rgba.png'
FX_PATH = SRC_DIR / 'timewarp_pocketwatch_fx_rgba.png'

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
PARTS_DIR.mkdir(parents=True, exist_ok=True)
OUT_DIR.mkdir(parents=True, exist_ok=True)

# Exact back-to-front V3 draw order (13 clean modular parts)
ORDER = [
    'gear_left',
    'gear_right',
    'chain',
    'pendulum',
    'winding_crown',
    'watch_case',
    'hour_hand',
    'minute_hand',
    'second_hand',
    'watch_lid',
    'watch_lid_outer',
    'fx_clock_ripple',
    'fx_time_slash',
]

# Calibrated pixel-exact geometry on 1024x1024 V2 hero art
PEG_CENTER = (495.0, 495.5)
HINGE_PIVOT = (330.0, 338.0)
LID_HINGE_DEG = 50.5        # Measured along painted 3-knuckle hinge barrel (294,390) -> (366,300) in Spine Y-up!
TWELVE_ANGLE_CW_DEG = 17.55 # Measured 17.55 deg CW from straight up -> dead-on 12-o'clock charcoal bar!

PIVOTS = {
    'gear_left':       (314.0, 610.0),
    'gear_right':      (754.0, 441.0),
    'chain':           (654.0, 720.0),
    'pendulum':        (486.0, 750.0),
    'winding_crown':   (600.0, 268.0),
    'watch_case':      PEG_CENTER,
    'hour_hand':       PEG_CENTER,
    'minute_hand':     PEG_CENTER,
    'second_hand':     PEG_CENTER,
    'watch_lid':       HINGE_PIVOT,
    'watch_lid_outer': HINGE_PIVOT,
    'fx_clock_ripple': PEG_CENTER,
    'fx_time_slash':   (230.0, 520.0),
}


def poly_mask(h: int, w: int, pts) -> np.ndarray:
    m = np.zeros((h, w), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m > 0


def keep_largest_cc(mask_bool: np.ndarray) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    if num <= 1:
        return mask_bool
    best = 1 + int(np.argmax(stats[1:, cv2.CC_STAT_AREA]))
    return labels == best


def remove_small_ccs(mask_bool: np.ndarray, min_area: int = 32) -> np.ndarray:
    num, labels, stats, _ = cv2.connectedComponentsWithStats(mask_bool.astype(np.uint8), connectivity=8)
    out = np.zeros_like(mask_bool)
    for i in range(1, num):
        if int(stats[i, cv2.CC_STAT_AREA]) >= min_area:
            out |= (labels == i)
    return out


def alpha_over(dst: np.ndarray, src: np.ndarray) -> np.ndarray:
    sa = src[..., 3:4].astype(np.float32) / 255.0
    da = dst[..., 3:4].astype(np.float32) / 255.0
    out_a = sa + da * (1.0 - sa)
    out_rgb = (
        src[..., :3].astype(np.float32) * sa
        + dst[..., :3].astype(np.float32) * da * (1.0 - sa)
    ) / np.maximum(out_a, 1e-6)
    res = np.zeros_like(dst)
    res[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    res[..., 3:4] = np.clip(out_a * 255.0, 0, 255).astype(np.uint8)
    return res


def despill_outer_green_fringe(rgba: np.ndarray) -> np.ndarray:
    """Cleanly neutralize any faint olive-green matting fringe strictly along the outer 3px alpha border."""
    out = rgba.copy()
    al = out[..., 3]
    opaque = al > 10
    if not opaque.any():
        return out
    dist_in = cv2.distanceTransform(opaque.astype(np.uint8), cv2.DIST_L2, 3)
    border = opaque & (dist_in <= 3.2)
    clean = (dist_in > 3.2) & (al > 210)
    ref_rgb = out[..., :3].astype(np.float32)
    known = clean.copy()
    for _ in range(5):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        s = cv2.blur(ref_rgb * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & (~known)
        ref_rgb[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k

    rgb = out[..., :3].astype(np.float32)
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    green_excess = g - np.maximum(r * 0.88 + b * 0.12, b)
    fringe = border & ((green_excess > 4.0) | ((al < 220) & (g > r * 0.90)))
    if fringe.any():
        blend = np.clip((3.5 - dist_in) / 3.0, 0.25, 1.0)[..., None]
        corrected = rgb * (1.0 - blend) + ref_rgb * blend
        corrected[..., 1] = np.minimum(corrected[..., 1], np.maximum(corrected[..., 0] * 0.90, corrected[..., 2]))
        out[..., :3] = np.where(fringe[..., None], np.clip(corrected, 0, 255).astype(np.uint8), out[..., :3])
    return out


def reconstruct_360_gear(
    hero: np.ndarray,
    cx: float,
    cy: float,
    sector_start_deg: float,
    r_max_bound: float,
    r_in_clip: float,
) -> np.ndarray:
    """Reconstruct a seamless 360-degree 8-tooth hollow cogwheel from an unobstructed 90-deg hero sector!"""
    H, W = hero.shape[:2]
    yy, xx = np.mgrid[:H, :W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    rad = np.hypot(dx, dy)
    ang = (np.degrees(np.arctan2(dy, dx)) + 360.0) % 360.0

    rel = (ang - sector_start_deg) % 90.0

    a_primary = np.radians(sector_start_deg + rel)
    sx1 = (cx + rad * np.cos(a_primary)).astype(np.float32)
    sy1 = (cy + rad * np.sin(a_primary)).astype(np.float32)
    samp1 = cv2.remap(
        hero, sx1, sy1, interpolation=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
    ).astype(np.float32)

    rel_shift = (rel + 45.0) % 90.0
    a_sec = np.radians(sector_start_deg + rel_shift)
    sx2 = (cx + rad * np.cos(a_sec)).astype(np.float32)
    sy2 = (cy + rad * np.sin(a_sec)).astype(np.float32)
    samp2 = cv2.remap(
        hero, sx2, sy2, interpolation=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
    ).astype(np.float32)

    d_seam = np.minimum(rel, 90.0 - rel)
    seam_w = np.clip((7.5 - d_seam) / 7.5, 0.0, 1.0)
    seam_w = 0.5 * (1.0 - np.cos(math.pi * seam_w)) * 0.5

    a1 = samp1[..., 3:4] / 255.0
    a2 = samp2[..., 3:4] / 255.0
    sw = seam_w[..., None]
    out_a = a1 * (1.0 - sw) + a2 * sw
    out_premul = samp1[..., :3] * a1 * (1.0 - sw) + samp2[..., :3] * a2 * sw
    out_rgb = np.where(out_a > 1e-4, out_premul / np.maximum(out_a, 1e-4), 0.0)

    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = np.clip(out_rgb, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(out_a[..., 0] * 255.0, 0, 255).astype(np.uint8)

    out[rad > r_max_bound] = 0
    out[rad < r_in_clip] = 0
    mask = remove_small_ccs(out[..., 3] > 20, min_area=500)
    out[~mask] = 0
    return out


def _sample_region_median(img: np.ndarray, x0: int, y0: int, x1: int, y1: int, fallback) -> np.ndarray:
    patch = img[y0:y1, x0:x1]
    m = patch[..., 3] > 200
    if m.any():
        return np.median(patch[m, :3], axis=0).astype(np.float32)
    return np.array(fallback, dtype=np.float32)


def craft_watch_lid_outer(hero: np.ndarray, watch_case: np.ndarray) -> np.ndarray:
    """Craft V3 closed hunter-case brass lid dome directly matching watch_case's exact palette & chunky matte gouache!

    Pivoted at HINGE_PIVOT = (330, 338), covers the watch dial + inner bezel flush while leaving a hint
    of watch_case's dark-slate cylindrical back-wall shadow along the right/bottom for authentic 3D thickness.
    Zero photoreal metallic gradients, zero fine ink lines — 100% V2 chunky matte gouache!
    """
    H, W = hero.shape[:2]
    yy, xx = np.mgrid[:H, :W].astype(np.float32)

    # Sample exact matte-gouache brass & slate palette directly from hero_rgba.png!
    brass_hi = _sample_region_median(hero, 175, 115, 225, 155, [200, 170, 97])     # Sunlit warm ochre
    brass_mid = _sample_region_median(hero, 95, 260, 125, 310, [170, 139, 73])     # Warm antique brass dome
    brass_bezel = _sample_region_median(hero, 480, 265, 560, 295, [143, 120, 66])  # Mid-shaded weathered brass
    brass_dark = _sample_region_median(hero, 90, 380, 125, 420, [116, 95, 54])     # Deep matte bronze shadow
    peg_gold = _sample_region_median(hero, 478, 478, 504, 504, [184, 145, 73])     # Medallion warm ochre
    slate_dark = _sample_region_median(hero, 530, 715, 620, 745, [54, 57, 66])     # Dark slate shadow
    lid_indigo = _sample_region_median(hero, 200, 200, 280, 280, [56, 58, 76])     # Recessed slate-indigo groove
    rim_contour = np.array([76.0, 65.0, 44.0], dtype=np.float32)                   # Warm dark-bronze local contour

    # Blend mid dome base cleanly between lid_brass_mid & bezel so it harmonizes seamlessly with both!
    dome_base = brass_mid * 0.58 + brass_bezel * 0.42
    dome_shade = brass_bezel * 0.55 + brass_dark * 0.45
    dome_deep_shade = brass_dark * 0.72 + slate_dark * 0.28
    recess_col = lid_indigo * 0.62 + slate_dark * 0.38
    recess_deep = recess_col * 0.76

    # Hinge-frame coordinates (u along hinge barrel at +50.5 deg Spine Y-up, v perpendicular toward open lid)
    th_h = math.radians(LID_HINGE_DEG)
    u_img = np.array([math.cos(th_h), -math.sin(th_h)], dtype=np.float32)
    v_img = np.array([-math.sin(th_h), -math.cos(th_h)], dtype=np.float32)
    u_h = (xx - HINGE_PIVOT[0]) * u_img[0] + (yy - HINGE_PIVOT[1]) * u_img[1]
    v_h = (xx - HINGE_PIVOT[0]) * v_img[0] + (yy - HINGE_PIVOT[1]) * v_img[1]

    # Front-face elliptical coordinate matching watch_case's 3/4 tilted brass bezel (fitted center ~ (499, 494),
    # radii ~ (220, 234) tilted 35 deg — completely covers parchment & inner ring while seating flush on bezel!)
    cx, cy = 498.5, 494.5
    th_el = math.radians(35.0)
    dx = xx - cx
    dy = yy - cy
    ex = dx * math.cos(th_el) + dy * math.sin(th_el)
    ey = -dx * math.sin(th_el) + dy * math.cos(th_el)
    ang = np.arctan2(ey, ex)

    # Organic hand-painted matte-gouache rim irregularity (gentle hand-cut faceted wobble + 2 subtle bezel nicks)
    wobble = (
        2.6 * np.sin(3.0 * ang + 0.7)
        + 1.9 * np.cos(5.0 * ang - 1.1)
        + 1.2 * np.sin(8.0 * ang + 2.2)
    )
    # Two subtle weathered brass notches matching watch_case's hand-painted silhouette language
    nick1 = -7.0 * np.exp(-((ang - 0.12) / 0.045) ** 2)
    nick2 = -5.5 * np.exp(-((ang + 2.05) / 0.040) ** 2)
    rx = 226.5 + wobble + nick1 + nick2
    ry = 239.0 + wobble + nick1 + nick2
    r_norm = np.hypot(ex / rx, ey / ry)

    # Signed radial distance in approximate pixels (negative inside lid)
    r_px = (r_norm - 1.0) * 232.0

    # Keep outer contour neatly inside the hinge line (v_h <= 2.5) so it doesn't jut past the hinge barrel!
    hinge_clip = v_h - 3.5
    sd_outer = np.maximum(r_px, hinge_clip)
    # Also smoothly include the forged brass hinge-lug bridge seamlessly joining the lid rim to the 3-knuckle barrel
    lug_u = np.abs(u_h + 2.0) - 52.0
    lug_v = np.maximum(v_h - 2.0, -24.0 - v_h)
    sd_lug = np.maximum(lug_u, lug_v)
    sd_outer = np.minimum(sd_outer, sd_lug)
    # Anti-aliased outer alpha mask (crisp 2.2px matte edge!)
    outer_alpha = np.clip((0.8 - sd_outer) / 2.2, 0.0, 1.0)

    # Build RGB layers on the dome (chunky matte gouache — crisp painterly bands, ZERO smooth 3D airbrush!)
    rgb = np.zeros((H, W, 3), dtype=np.float32)
    rgb[:] = dome_base

    # 1. Broad chunky lower-right shadow band (decisive flat-painted gouache massing, light from top-left!)
    #    Directional coordinate along bottom-right light axis (+0.76, +0.65)
    lx = (xx - cx) * 0.72 + (yy - cy) * 0.69
    # Irregular hand-painted shadow edge wobble
    sh_wobble = 6.0 * np.sin(4.0 * ang - 0.4) + 3.5 * np.cos(7.0 * ang + 1.3)
    # Broad warm shaded lower-right crescent across outer half of dome
    cres1 = np.clip((lx + r_norm * 110.0 - 155.0 + sh_wobble) / 14.0, 0.0, 1.0)
    rgb = rgb * (1.0 - cres1[..., None]) + dome_shade * cres1[..., None]

    # Deeper lower-right outer bevel shadow crescent (matching watch_case's bold outer shadow lip!)
    cres2_sd = np.hypot((xx - (cx - 24.0)) / 216.0, (yy - (cy - 26.0)) / 226.0)
    cres2 = np.clip((cres2_sd - 0.92 + sh_wobble * 0.004) / 0.035, 0.0, 1.0) * np.clip((lx + 30.0) / 60.0, 0.0, 1.0)
    rgb = rgb * (1.0 - cres2[..., None]) + dome_deep_shade * cres2[..., None]

    # 2. Chunky upper-left matte-gouache highlight strokes (exact broken-patch language of watch_lid top-left rim!)
    #    Two broad curved matte patches along upper-left bevel & dome crown
    hl_band_outer = (
        np.clip((r_norm - 0.77) / 0.025, 0.0, 1.0)
        * np.clip((0.955 - r_norm) / 0.025, 0.0, 1.0)
        * np.clip((-lx - 32.0 + 9.0 * np.sin(6.0 * ang)) / 24.0, 0.0, 1.0)
    )
    # Subtle painterly break in the middle of the outer highlight stroke (like watch_lid's two distinct gouache strokes!)
    hl_gap = 1.0 - 0.65 * np.exp(-((ang + 2.38) / 0.14) ** 2)
    hl_outer = np.clip(hl_band_outer * hl_gap, 0.0, 1.0)
    rgb = rgb * (1.0 - hl_outer[..., None] * 0.88) + brass_hi * (hl_outer[..., None] * 0.88)

    # Broad soft matte highlight crescent inside the mid-dome upper-left
    hl_mid_dist = np.hypot((xx - (cx - 48.0)) / 128.0, (yy - (cy - 54.0)) / 132.0)
    hl_mid = (
        np.clip((0.92 - hl_mid_dist + 0.035 * np.sin(5.0 * ang + 0.6)) / 0.09, 0.0, 1.0)
        * np.clip((0.70 - r_norm) / 0.05, 0.0, 1.0)
        * np.clip((-lx + 20.0) / 55.0, 0.0, 1.0)
    )
    dome_lit = brass_mid * 0.45 + brass_hi * 0.55
    rgb = rgb * (1.0 - hl_mid[..., None] * 0.62) + dome_lit * (hl_mid[..., None] * 0.62)

    # 3. Bold simple concentric recessed dark-slate ring (iconic living_shield / aeonglass clarity!)
    #    Slightly irregular hand-painted concentric ring around dial center (498, 495)
    ring_wob = 0.008 * np.sin(4.0 * ang + 1.2) + 0.005 * np.cos(7.0 * ang - 0.5)
    r_ring = r_norm + ring_wob
    # Outer bright bevel lip on lower-right of groove (catching top-left light on the far wall of the groove!)
    ring_catch = (
        np.clip((r_ring - 0.728) / 0.012, 0.0, 1.0)
        * np.clip((0.768 - r_ring) / 0.014, 0.0, 1.0)
        * np.clip((lx + 45.0) / 70.0, 0.18, 1.0)
    )
    rgb = rgb * (1.0 - ring_catch[..., None] * 0.72) + brass_hi * (ring_catch[..., None] * 0.72)

    # Recessed dark-slate groove itself (r_norm in [0.645..0.732], bold ~19px chunky groove!)
    ring_mask = np.clip((r_ring - 0.645) / 0.011, 0.0, 1.0) * np.clip((0.732 - r_ring) / 0.011, 0.0, 1.0)
    # Deeper cast shadow along upper-left edge of groove (inside wall shadowed from top-left light)
    ring_inner_sh = np.clip((r_ring - 0.695) / 0.020, 0.0, 1.0) * np.clip((-lx + 70.0) / 90.0, 0.2, 1.0)
    ring_col = recess_col * (1.0 - ring_inner_sh[..., None] * 0.65) + recess_deep * (ring_inner_sh[..., None] * 0.65)
    rgb = rgb * (1.0 - ring_mask[..., None]) + ring_col * ring_mask[..., None]

    # Subtle weathered brass bevel lip just inside the dark ring on upper-left
    ring_in_hi = (
        np.clip((r_ring - 0.618) / 0.012, 0.0, 1.0)
        * np.clip((0.646 - r_ring) / 0.010, 0.0, 1.0)
        * np.clip((-lx + 35.0) / 80.0, 0.15, 1.0)
    )
    rgb = rgb * (1.0 - ring_in_hi[..., None] * 0.65) + brass_hi * (ring_in_hi[..., None] * 0.65)

    # 4. Small central matte brass medallion boss (centered on PEG_CENTER = (495, 495.5)!)
    #    Chunky cast shadow offset +6px down-right matching the hero center peg shadow!
    md_sh_r = np.hypot(xx - (PEG_CENTER[0] + 6.5), yy - (PEG_CENTER[1] + 7.5))
    md_sh_m = np.clip((55.0 - md_sh_r) / 3.0, 0.0, 1.0)
    rgb = rgb * (1.0 - md_sh_m[..., None] * 0.85) + recess_col * (md_sh_m[..., None] * 0.85)

    # Outer medallion disc (r ~ 50px, subtle organic irregularity)
    md_dx = xx - PEG_CENTER[0]
    md_dy = yy - PEG_CENTER[1]
    md_ang = np.arctan2(md_dy, md_dx)
    md_r = np.hypot(md_dx, md_dy) + 1.4 * np.sin(4.0 * md_ang + 0.5)
    md_m = np.clip((50.0 - md_r) / 2.2, 0.0, 1.0)
    md_lx = md_dx * 0.72 + md_dy * 0.69
    md_col = np.zeros_like(rgb)
    md_col[:] = brass_mid
    # Lower-right shadow crescent on medallion
    md_sh = np.clip((md_lx - 8.0) / 14.0, 0.0, 1.0)
    md_col = md_col * (1.0 - md_sh[..., None]) + dome_shade * md_sh[..., None]
    # Upper-left warm highlight crescent on medallion
    md_hi = np.clip((-md_lx - 14.0) / 12.0, 0.0, 1.0) * np.clip((md_r - 24.0) / 8.0, 0.0, 1.0)
    md_col = md_col * (1.0 - md_hi[..., None] * 0.85) + brass_hi * (md_hi[..., None] * 0.85)
    # Dark outer contour around medallion boss (3px warm bronze)
    md_edge = np.clip((md_r - 46.2) / 1.8, 0.0, 1.0)
    md_col = md_col * (1.0 - md_edge[..., None] * 0.78) + rim_contour * (md_edge[..., None] * 0.78)
    rgb = rgb * (1.0 - md_m[..., None]) + md_col * md_m[..., None]

    # Inner recessed dark collar + central warm-ochre boss stud (r ~ 22px, mirroring hero peg!)
    stud_sh_r = np.hypot(md_dx - 2.5, md_dy - 3.0)
    stud_sh = np.clip((26.0 - stud_sh_r) / 2.0, 0.0, 1.0)
    rgb = rgb * (1.0 - stud_sh[..., None] * 0.78) + brass_dark * (stud_sh[..., None] * 0.78)
    stud_m = np.clip((22.0 - md_r) / 1.8, 0.0, 1.0)
    stud_col = peg_gold * (1.0 - np.clip((md_lx - 4.0) / 12.0, 0.0, 1.0)[..., None] * 0.25)
    stud_hi = np.clip((-md_lx - 5.0) / 9.0, 0.0, 1.0)
    stud_col = stud_col * (1.0 - stud_hi[..., None] * 0.55) + brass_hi * (stud_hi[..., None] * 0.55)
    rgb = rgb * (1.0 - stud_m[..., None]) + stud_col * stud_m[..., None]

    # 5. Thin irregular matte dark-bronze outer rim contour (matching watch_case / watch_lid edge weight!)
    rim_m = np.clip((sd_outer + 5.2 + 1.0 * np.sin(6.0 * ang)) / 2.2, 0.0, 1.0)
    rgb = rgb * (1.0 - rim_m[..., None] * 0.72) + rim_contour * (rim_m[..., None] * 0.72)

    # 6. Subtle deterministic matte gouache brushwork grain (strictly low-amplitude, zero digital noise!)
    rng = np.random.default_rng(4207)
    coarse = rng.normal(0.0, 1.0, (H // 8, W // 8)).astype(np.float32)
    brush = cv2.resize(coarse, (W, H), interpolation=cv2.INTER_CUBIC)
    brush = cv2.GaussianBlur(brush, (15, 15), 3.8)
    # Gently modulate value by +-5.5 RGB (matching watch_case's matte gouache mottling!)
    rgb = np.clip(rgb + brush[..., None] * 5.5, 0, 255)

    lid_outer = np.zeros((H, W, 4), dtype=np.uint8)
    lid_outer[..., :3] = rgb.astype(np.uint8)
    lid_outer[..., 3] = np.clip(outer_alpha * 255.0, 0, 255).astype(np.uint8)

    # 7. Composite the REAL painted 3-knuckle brass hinge barrel directly from hero_rgba.png onto (330, 338)!
    #    Tightly trimmed to the 3 knuckles so ZERO open-lid outer rim spike leaks onto the closed dome!
    hinge_barrel_poly = poly_mask(H, W, [
        (358, 297), (373, 307), (338, 350), (301, 396), (285, 384), (322, 339),
    ])
    hinge_barrel = np.zeros_like(hero)
    hb_mask = hinge_barrel_poly & (hero[..., 3] > 60)
    hinge_barrel[hb_mask] = hero[hb_mask]
    hb_alpha = cv2.GaussianBlur(hb_mask.astype(np.float32), (3, 3), 0.7)
    hinge_barrel[..., 3] = np.clip(hinge_barrel[..., 3].astype(np.float32) * hb_alpha, 0, 255).astype(np.uint8)
    lid_outer = alpha_over(lid_outer, hinge_barrel)

    return lid_outer


def craft_second_hand(hero: np.ndarray, fx_raw: np.ndarray) -> np.ndarray:
    """Craft V3 slender antique pocketwatch escapement second hand in exact V2 matte-gouache style!

    Matches `hour_hand` & `minute_hand` charcoal (`[43, 52, 55]`) and center peg warm ochre (`[184, 145, 73]`):
      - Forward needle: 154px (slightly longer & sleeker than minute_hand's 142px, reaches outer tick marks)
      - Counterweight tail: 34px behind peg with classic pocketwatch teardrop counterweight bulb
      - Warm ochre center pivot cap sitting cleanly over hour & minute rings
      - Pre-rotated by exact TWELVE_ANGLE_CW_DEG = 17.55 deg CW so rotation=0 points dead-on 12:00!
    """
    # Sample exact hand charcoal & peg gold from source artwork
    q_min = fx_raw[0:512, 512:1024]
    m_dark = (q_min[..., 3] > 200) & (q_min[..., 0] < 80)
    charcoal = np.median(q_min[m_dark, :3], axis=0).astype(np.float32) if m_dark.any() else np.array([43., 52., 55.])
    charcoal_hi = np.clip(charcoal + np.array([15., 16., 16.]), 0, 255)
    peg_gold = _sample_region_median(hero, 478, 478, 504, 504, [184, 145, 73])
    peg_hi = _sample_region_median(hero, 175, 115, 225, 155, [202, 172, 98])
    peg_dark = _sample_region_median(hero, 315, 340, 345, 370, [118, 96, 54])

    # Render upright at 2x supersampling on 512x512 canvas with pivot at (256, 360), tip at y = 52 (308px = 154px * 2)
    S = 512
    cx, cy = 256.0, 360.0
    tip_y = 52.0  # cur_len = 308px -> scaled 0.5x onto 1024 canvas = exact 154.0px!
    yy, xx = np.mgrid[:S, :S].astype(np.float32)
    dx = xx - cx
    dy = yy - cy  # negative = upward toward 12:00 tip, positive = downward toward counterweight tail

    canvas = np.zeros((S, S, 4), dtype=np.uint8)

    # 1. Slender tapered matte-charcoal needle shaft (upward: y from cy down to tip_y = 52)
    #    Half-width at hub = 7.4px (3.7px final -> 7.4px full width), tapering cleanly to 2.8px (1.4px half-width) at tip
    needle_pts = np.array([
        [cx - 7.8, cy + 8.0],
        [cx - 6.8, cy - 36.0],
        [cx - 5.2, cy - 130.0],
        [cx - 3.6, cy - 245.0],
        [cx - 2.3, tip_y + 4.0],
        [cx,       tip_y],
        [cx + 2.3, tip_y + 4.0],
        [cx + 3.6, cy - 245.0],
        [cx + 5.2, cy - 130.0],
        [cx + 6.8, cy - 36.0],
        [cx + 7.8, cy + 8.0],
    ], dtype=np.float32)

    # 2. Antique teardrop counterweight tail (34px final = 68px at 2x below cy -> y = 360..428!)
    tail_stem = np.array([
        [cx - 6.4, cy],
        [cx + 6.4, cy],
        [cx + 5.2, cy + 44.0],
        [cx - 5.2, cy + 44.0],
    ], dtype=np.float32)

    # Build crisp anti-aliased charcoal mask (needle + stem + teardrop counterweight bulb)
    ch_mask = np.zeros((S, S), dtype=np.float32)
    tmp = np.zeros((S, S), dtype=np.uint8)
    cv2.fillPoly(tmp, [np.round(needle_pts).astype(np.int32)], 255, cv2.LINE_AA)
    cv2.fillPoly(tmp, [np.round(tail_stem).astype(np.int32)], 255, cv2.LINE_AA)
    # Teardrop counterweight bulb centered around cy + 50 (bulb reaches cy + 68 = 34px final!)
    # Shape: slightly wider pear at bottom (cy+54), tapering cleanly into stem at cy+32
    ty = (yy - (cy + 50.0)) / 18.5
    taper = np.clip(1.0 + 0.32 * ty, 0.35, 1.32)
    teardrop_r = np.hypot(dx / (14.5 * taper), ty)
    bulb_a = np.clip((1.03 - teardrop_r) / 0.08, 0.0, 1.0)
    # Hub dark collar under brass cap (r = 30px at 2x -> 15px final)
    hub_dark_a = np.clip((30.5 - np.hypot(dx, dy)) / 2.2, 0.0, 1.0)

    ch_mask = np.maximum(tmp.astype(np.float32) / 255.0, np.maximum(bulb_a, hub_dark_a))

    # Paint matte charcoal with subtle left-edge gouache highlight bevel (matching top-left lighting!)
    ch_rgb = np.zeros((S, S, 3), dtype=np.float32)
    ch_rgb[:] = charcoal
    left_bevel = np.clip((-dx - 0.5) / 3.5, 0.0, 1.0) * 0.55
    ch_rgb = ch_rgb * (1.0 - left_bevel[..., None]) + charcoal_hi * left_bevel[..., None]

    # Small warm antique-ochre teardrop jewel dot inside counterweight bulb (pure horological charm!)
    dot_r = np.hypot(dx, yy - (cy + 53.0))
    dot_m = np.clip((6.8 - dot_r) / 1.8, 0.0, 1.0)
    ch_rgb = ch_rgb * (1.0 - dot_m[..., None]) + peg_gold * dot_m[..., None]

    canvas[..., :3] = np.clip(ch_rgb, 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(ch_mask * 255.0, 0, 255).astype(np.uint8)

    # 3. Warm ochre-brass circular center pivot cap (r = 27px at 2x -> 13.5px final, matching center peg!)
    cap_r = np.hypot(dx, dy)
    cap_a = np.clip((26.5 - cap_r) / 2.2, 0.0, 1.0)
    cap_lx = dx * 0.72 + dy * 0.69
    cap_rgb = np.zeros((S, S, 3), dtype=np.float32)
    cap_rgb[:] = peg_gold
    cap_sh = np.clip((cap_lx - 5.0) / 10.0, 0.0, 1.0)
    cap_rgb = cap_rgb * (1.0 - cap_sh[..., None] * 0.55) + peg_dark * (cap_sh[..., None] * 0.55)
    cap_hi = np.clip((-cap_lx - 6.0) / 9.0, 0.0, 1.0)
    cap_rgb = cap_rgb * (1.0 - cap_hi[..., None] * 0.60) + peg_hi * (cap_hi[..., None] * 0.60)
    # Subtle dark-bronze cap rim
    cap_rim = np.clip((cap_r - 22.8) / 1.8, 0.0, 1.0)
    cap_rgb = cap_rgb * (1.0 - cap_rim[..., None] * 0.65) + peg_dark * (cap_rim[..., None] * 0.65)

    cap_layer = np.zeros((S, S, 4), dtype=np.uint8)
    cap_layer[..., :3] = np.clip(cap_rgb, 0, 255).astype(np.uint8)
    cap_layer[..., 3] = np.clip(cap_a * 255.0, 0, 255).astype(np.uint8)
    canvas = alpha_over(canvas, cap_layer)

    # Place dead-on PEG_CENTER (495, 495.5) pre-rotated +17.55 deg CW using the EXACT same function as hour/minute!
    return place_hand_on_peg(
        canvas, ring_cx=cx, ring_cy=cy, tip_y=tip_y,
        target_len=154.0, angle_cw_deg=TWELVE_ANGLE_CW_DEG,
    )


def extract_hero_parts(hero_raw: np.ndarray) -> dict[str, np.ndarray]:
    H, W = hero_raw.shape[:2]
    hero = despill_outer_green_fringe(hero_raw)
    al = hero[..., 3] > 18
    yy, xx = np.mgrid[:H, :W]

    # ------------------------------------------------------------------
    # 1. Exact Watch Case outer silhouette mask (bezel + dark-slate side wall + dial)
    #    Extended ~6px cleanly underneath the 3-knuckle hinge barrel so moving watch_lid
    #    (now drawn IN FRONT of watch_case!) NEVER exposes a sliver gap along the bezel!
    # ------------------------------------------------------------------
    watch_case_poly = poly_mask(H, W, [
        # Top-left along hinge seam (follows smooth outer bezel arc, zero lid-rim horn!)
        (376, 296), (400, 274), (424, 263), (456, 252), (484, 258), (508, 246),
        # Top bezel arc (cleanly separating winding_crown stem at y~256..292)
        (554, 254), (586, 264), (620, 278), (648, 294),
        # Right dark-slate cylindrical side wall (cleanly separating gear_right with zero brown tooth nib!)
        (676, 312), (702, 336), (726, 366), (748, 398), (762, 434),
        (769, 464), (766, 474), (776, 496), (777, 520), (767, 540),
        (762, 558), (758, 580), (752, 610), (742, 640), (726, 668),
        # Bottom-right dark-slate casing rim (cleanly separating chain lug!)
        (706, 692), (678, 712), (646, 730), (610, 746), (570, 756),
        # Bottom dark-slate rim (cleanly separating pendulum shaft at y=753!)
        (526, 758), (486, 754), (446, 750), (410, 738),
        # Left ochre bezel arc (cleanly separating gear_left, preserving weathered chip at (286,567)!)
        (376, 720), (344, 696), (316, 666), (296, 634), (284, 606),
        (278, 576), (286, 567), (271, 550), (267, 520), (269, 490),
        (274, 456), (284, 424), (292, 396), (308, 374), (334, 336), (362, 302),
    ])
    case_mask = keep_largest_cc(al & watch_case_poly)
    watch_case = np.zeros_like(hero)
    watch_case[case_mask] = hero[case_mask]

    # Clean chain-prong overlap & pendulum recess notch on dark-slate underside of watch_case
    r_c, g_c, b_c = watch_case[..., 0].astype(float), watch_case[..., 1].astype(float), watch_case[..., 2].astype(float)
    chain_patch_zone = case_mask & poly_mask(H, W, [(618, 712), (690, 682), (696, 736), (620, 756)])
    brass_on_slate = chain_patch_zone & (((r_c - b_c) > 12) | (r_c > 86))
    brass_on_slate = (cv2.dilate(brass_on_slate.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0) & chain_patch_zone
    if brass_on_slate.any():
        clean_slate = chain_patch_zone & (~brass_on_slate) & (watch_case[..., 3] > 200)
        slate_rgb = np.median(watch_case[clean_slate, :3], axis=0) if clean_slate.any() else np.array([56, 61, 67])
        inpainted = cv2.inpaint(watch_case[..., :3], brass_on_slate.astype(np.uint8) * 255, 7, cv2.INPAINT_TELEA)
        watch_case[brass_on_slate, :3] = np.clip(
            inpainted[brass_on_slate].astype(np.float32) * 0.45 + slate_rgb * 0.55, 0, 255
        ).astype(np.uint8)

    pend_rim_zone = case_mask & (xx >= 472) & (xx <= 502) & (yy >= 742) & (yy <= 758)
    warm_pend = pend_rim_zone & ((r_c - b_c) > 12)
    warm_pend = (cv2.dilate(warm_pend.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0) & pend_rim_zone
    if warm_pend.any():
        ref_p = case_mask & (xx >= 445) & (xx <= 530) & (yy >= 736) & (yy <= 754) & (~warm_pend)
        slate_p = np.median(watch_case[ref_p, :3], axis=0) if ref_p.any() else np.array([53, 56, 62])
        watch_case[warm_pend, :3] = np.clip(slate_p, 0, 255).astype(np.uint8)

    # ------------------------------------------------------------------
    # 2. Watch Lid (V3: NOW IN FRONT OF watch_case & hands!)
    #    Cleanly carries the real painted 3-knuckle brass hinge barrel right along (294, 394) -> (374, 296)
    #    with ZERO synthetic rectangular flap protruding onto the watch bezel!
    # ------------------------------------------------------------------
    lid_poly = poly_mask(H, W, [
        (0, 0), (470, 0), (470, 240), (390, 274), (376, 298),
        (340, 344), (296, 398), (272, 412), (242, 434), (165, 495), (0, 495),
    ])
    lid_mask = keep_largest_cc(al & lid_poly)
    watch_lid = np.zeros_like(hero)
    watch_lid[lid_mask] = hero[lid_mask]

    # Softly anti-alias just the 1px cut edge along the lower-right hinge groove so it sits cleanly over watch_case
    hinge_seam_band = poly_mask(H, W, [
        (372, 290), (384, 300), (302, 404), (288, 394),
    ])
    seam_edge = lid_mask & hinge_seam_band
    if seam_edge.any():
        soft_a = cv2.GaussianBlur(lid_mask.astype(np.float32), (3, 3), 0.7)
        watch_lid[..., 3] = np.where(
            seam_edge,
            np.clip(watch_lid[..., 3].astype(np.float32) * np.clip(soft_a * 1.15, 0.0, 1.0), 0, 255).astype(np.uint8),
            watch_lid[..., 3],
        )

    # ------------------------------------------------------------------
    # 2b. NEW V3 Part: Closed Hunter-Case Brass Lid Dome (`watch_lid_outer`)
    # ------------------------------------------------------------------
    watch_lid_outer = craft_watch_lid_outer(hero, watch_case)

    # ------------------------------------------------------------------
    # 3. Winding Crown + Arched Bow Hoop + stem underlap behind watch_case!
    # ------------------------------------------------------------------
    crown_poly = poly_mask(H, W, [
        (515, 55), (765, 55), (765, 255), (670, 260), (642, 272),
        (618, 276), (584, 264), (552, 252), (515, 245),
    ])
    crown_mask = keep_largest_cc(al & crown_poly)
    winding_crown = np.zeros_like(hero)
    winding_crown[crown_mask] = hero[crown_mask]

    crown_under = np.zeros_like(hero)
    stem_pts = np.array([[572, 252], [634, 272], [620, 310], [560, 290]], np.int32)
    cv2.fillPoly(crown_under, [stem_pts], (76, 75, 69, 255))
    stem_hi = np.array([[584, 256], [612, 266], [600, 302], [574, 292]], np.int32)
    cv2.fillPoly(crown_under, [stem_hi], (104, 88, 58, 255))
    winding_crown = alpha_over(crown_under, winding_crown)

    # ------------------------------------------------------------------
    # 4. Pendulum (vertical brass rod + crescent moon bob + 64px upward shaft extension!)
    # ------------------------------------------------------------------
    pend_poly = poly_mask(H, W, [
        (468, 753), (505, 753), (505, 845), (568, 845),
        (568, 1005), (410, 1005), (410, 845), (468, 845),
    ])
    pend_mask = keep_largest_cc(al & pend_poly)
    pendulum = np.zeros_like(hero)
    pendulum[pend_mask] = hero[pend_mask]

    shaft_sample = pendulum[766:790, 470:504].copy()
    pend_under = np.zeros_like(hero)
    for y_dst in range(690, 758):
        src_row = shaft_sample[(y_dst - 690) % shaft_sample.shape[0]].astype(np.float32)
        shade = 0.72 + 0.28 * ((y_dst - 690) / 68.0)
        src_row[..., :3] *= shade
        pend_under[y_dst, 470:504] = np.clip(src_row, 0, 255).astype(np.uint8)
    cv2.circle(pend_under, (486, 692), 11, (90, 76, 44, 255), -1, cv2.LINE_AA)
    pendulum = alpha_over(pend_under, pendulum)

    # ------------------------------------------------------------------
    # 5. Chunky 6-Link Brass Fob Chain + behind-case lug underlap!
    # ------------------------------------------------------------------
    chain_poly = poly_mask(H, W, [
        (624, 742), (656, 698), (682, 692), (710, 720),
        (935, 810), (935, 960), (618, 960), (620, 762),
    ])
    below_case = ~watch_case_poly
    r_h, g_h, b_h = hero[..., 0].astype(float), hero[..., 1].astype(float), hero[..., 2].astype(float)
    warm_brass = ((r_h - b_h) > 15) | (r_h > 92)
    clean_chain_zone = (below_case & ((yy >= 760) | warm_brass)) | (
        watch_case_poly & poly_mask(H, W, [(624, 712), (690, 688), (696, 744), (624, 752)]) & warm_brass
    )
    chain_mask = keep_largest_cc(al & chain_poly & clean_chain_zone)
    chain = np.zeros_like(hero)
    chain[chain_mask] = hero[chain_mask]

    chain_under = np.zeros_like(hero)
    cv2.ellipse(chain_under, (652, 716), (22, 32), -24, 0, 360, (108, 88, 52, 255), 14, cv2.LINE_AA)
    chain = alpha_over(chain_under, chain)

    # ------------------------------------------------------------------
    # 6 & 7. Complete 360-Degree 8-Tooth Hollow Bronze Cogwheels!
    # ------------------------------------------------------------------
    gear_right = reconstruct_360_gear(
        hero, cx=754.0, cy=441.0, sector_start_deg=-54.0, r_max_bound=196.0, r_in_clip=68.0
    )
    gear_left = reconstruct_360_gear(
        hero, cx=314.0, cy=610.0, sector_start_deg=114.0, r_max_bound=154.0, r_in_clip=48.0
    )

    return {
        'gear_left':       gear_left,
        'gear_right':      gear_right,
        'chain':           chain,
        'pendulum':        pendulum,
        'winding_crown':   winding_crown,
        'watch_case':      watch_case,
        'watch_lid':       watch_lid,
        'watch_lid_outer': watch_lid_outer,
    }


def place_hand_on_peg(
    quad_rgba: np.ndarray,
    ring_cx: float,
    ring_cy: float,
    tip_y: float,
    target_len: float,
    angle_cw_deg: float,
    canvas_size: tuple[int, int] = (1024, 1024),
    peg_center: tuple[float, float] = PEG_CENTER,
) -> np.ndarray:
    """Scale a vertical clock hand cleanly around its exact pivot ring center and pre-rotate it CW
    by `angle_cw_deg` onto `peg_center` so bone rotation=0 points dead-on the 12-o'clock bar!"""
    H, W = canvas_size
    cur_len = ring_cy - tip_y
    scale = target_len / cur_len

    M = cv2.getRotationMatrix2D((ring_cx, ring_cy), -angle_cw_deg, scale)
    M[0, 2] += peg_center[0] - ring_cx
    M[1, 2] += peg_center[1] - ring_cy

    q = quad_rgba.astype(np.float32)
    a = q[..., 3:4] / 255.0
    premul = np.concatenate([q[..., :3] * a, q[..., 3:4]], axis=-1)
    warped = cv2.warpAffine(
        premul, M, (W, H),
        flags=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )
    wa = np.clip(warped[..., 3:4], 0.0, 255.0)
    w_rgb = np.where(wa > 1.0, warped[..., :3] / np.maximum(wa / 255.0, 1e-4), 0.0)
    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = np.clip(w_rgb, 0, 255).astype(np.uint8)
    out[..., 3:4] = np.clip(wa, 0, 255).astype(np.uint8)
    return out


def place_fx_centered(
    quad_rgba: np.ndarray,
    src_cx: float,
    src_cy: float,
    scale: float,
    dst_cx: float,
    dst_cy: float,
    canvas_size: tuple[int, int] = (1024, 1024),
) -> np.ndarray:
    H, W = canvas_size
    M = np.array([
        [scale, 0.0, dst_cx - src_cx * scale],
        [0.0, scale, dst_cy - src_cy * scale],
    ], dtype=np.float32)
    q = quad_rgba.astype(np.float32)
    a = q[..., 3:4] / 255.0
    premul = np.concatenate([q[..., :3] * a, q[..., 3:4]], axis=-1)
    warped = cv2.warpAffine(
        premul, M, (W, H),
        flags=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_CONSTANT,
        borderValue=(0, 0, 0, 0),
    )
    wa = np.clip(warped[..., 3:4], 0.0, 255.0)
    w_rgb = np.where(wa > 1.0, warped[..., :3] / np.maximum(wa / 255.0, 1e-4), 0.0)
    out = np.zeros((H, W, 4), np.uint8)
    out[..., :3] = np.clip(w_rgb, 0, 255).astype(np.uint8)
    out[..., 3:4] = np.clip(wa, 0, 255).astype(np.uint8)
    return out


def extract_fx_parts(hero_raw: np.ndarray, fx_raw: np.ndarray) -> dict[str, np.ndarray]:
    hero = despill_outer_green_fringe(hero_raw)
    fx = despill_outer_green_fringe(fx_raw)

    q_hour   = fx[0:512,   0:512]
    q_min    = fx[0:512,   512:1024]
    q_ripple = fx[512:1024, 0:512]
    q_slash  = fx[512:1024, 512:1024]

    hour_hand = place_hand_on_peg(
        q_hour, ring_cx=255.1, ring_cy=413.5, tip_y=43.0,
        target_len=102.0, angle_cw_deg=TWELVE_ANGLE_CW_DEG,
    )
    minute_hand = place_hand_on_peg(
        q_min, ring_cx=255.5, ring_cy=440.0, tip_y=44.0,
        target_len=142.0, angle_cw_deg=TWELVE_ANGLE_CW_DEG,
    )
    second_hand = craft_second_hand(hero, fx)

    fx_clock_ripple = place_fx_centered(
        q_ripple, src_cx=255.5, src_cy=257.0, scale=0.98,
        dst_cx=PEG_CENTER[0], dst_cy=PEG_CENTER[1],
    )
    fx_time_slash = place_fx_centered(
        q_slash, src_cx=254.5, src_cy=255.5, scale=1.02,
        dst_cx=PIVOTS['fx_time_slash'][0], dst_cy=PIVOTS['fx_time_slash'][1],
    )

    return {
        'hour_hand':       hour_hand,
        'minute_hand':     minute_hand,
        'second_hand':     second_hand,
        'fx_clock_ripple': fx_clock_ripple,
        'fx_time_slash':   fx_time_slash,
    }


def crop_and_save(name: str, full_rgba: np.ndarray, pad: int = 4) -> dict:
    H, W = full_rgba.shape[:2]
    ys, xs = np.where(full_rgba[..., 3] > 6)
    assert len(xs) > 0, f'Empty extracted part: {name}'
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(W, int(xs.max()) + 1 + pad)
    y1 = min(H, int(ys.max()) + 1 + pad)
    crop = full_rgba[y0:y1, x0:x1]
    Image.fromarray(crop).save(PARTS_DIR / f'{name}.png', optimize=True)
    return {
        'x': x0,
        'y': y0,
        'w': x1 - x0,
        'h': y1 - y0,
        'pivot': list(PIVOTS[name]),
    }


def render_composite_bg(rgba: np.ndarray, bg=(28, 32, 42)) -> np.ndarray:
    a = rgba[..., 3:4].astype(np.float32) / 255.0
    out = rgba[..., :3].astype(np.float32) * a + np.array(bg, np.float32) * (1.0 - a)
    return np.clip(out, 0, 255).astype(np.uint8)


def main() -> None:
    hero_raw = np.array(Image.open(HERO_PATH).convert('RGBA'))
    fx_raw = np.array(Image.open(FX_PATH).convert('RGBA'))
    assert hero_raw.shape == (1024, 1024, 4), f'Unexpected hero size: {hero_raw.shape}'
    assert fx_raw.shape == (1024, 1024, 4), f'Unexpected fx size: {fx_raw.shape}'

    parts = {}
    parts.update(extract_hero_parts(hero_raw))
    parts.update(extract_fx_parts(hero_raw, fx_raw))

    meta = {}
    for name in ORDER:
        meta[name] = crop_and_save(name, parts[name])
        m = meta[name]
        print(f'  {name:16s}: bbox=({m["x"]:3d},{m["y"]:3d}) size={m["w"]:3d}x{m["h"]:3d} pivot={m["pivot"]}')
    (PARTS_DIR / 'meta.json').write_text(json.dumps(meta, indent=2), encoding='utf-8')

    # ------------------------------------------------------------------
    # Build V3 Visual Self-Review Boards:
    #   1) out/parts_audit.png:
    #      [1. Reassembled Open + 3 Hands @ 12:00] | [2. Closed Hunter Case (watch_lid_outer flush!)]
    #      [3. Dial Zoom 2.5x: 3-Hand 12:00 Alignment] | [4. Hinge Seam + 360 Gears Audit]
    #   2) out/parts_gallery.png: all 13 individual parts on dark slate with pivot crosshairs!
    # ------------------------------------------------------------------
    reassembled_open = np.zeros_like(hero_raw)
    for name in ORDER:
        if name.startswith('fx_') or name == 'watch_lid_outer':
            continue
        reassembled_open = alpha_over(reassembled_open, parts[name])

    reassembled_closed = np.zeros_like(hero_raw)
    for name in ORDER:
        if name.startswith('fx_') or name == 'watch_lid':
            continue
        reassembled_closed = alpha_over(reassembled_closed, parts[name])

    p1 = cv2.resize(render_composite_bg(reassembled_open), (512, 512), interpolation=cv2.INTER_AREA)
    for pname in ('gear_left', 'gear_right', 'watch_lid', 'winding_crown', 'pendulum', 'chain', 'watch_case'):
        px, py = int(PIVOTS[pname][0] * 0.5), int(PIVOTS[pname][1] * 0.5)
        cv2.circle(p1, (px, py), 4, (80, 255, 220), -1)
    cv2.putText(p1, '1. V3 OPEN REST + 3 HANDS (12:00) + FRONT LID', (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (140, 255, 220), 1, cv2.LINE_AA)

    p2 = cv2.resize(render_composite_bg(reassembled_closed), (512, 512), interpolation=cv2.INTER_AREA)
    hx, hy = int(HINGE_PIVOT[0] * 0.5), int(HINGE_PIVOT[1] * 0.5)
    cv2.drawMarker(p2, (hx, hy), (0, 255, 255), cv2.MARKER_CROSS, 14, 1)
    cv2.putText(p2, '2. V3 CLOSED HUNTER CASE (watch_lid_outer FLUSH!)', (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.47, (255, 240, 180), 1, cv2.LINE_AA)

    # Panel 3: 2.5x close-up of dial + hour/minute/second hands pointing dead-on 12:00 bar!
    dial_crop = render_composite_bg(reassembled_open)[295:695, 295:695]
    p3 = cv2.resize(dial_crop, (512, 512), interpolation=cv2.INTER_CUBIC)
    s_d = 512.0 / 400.0
    pcx, pcy = int((PEG_CENTER[0] - 295) * s_d), int((PEG_CENTER[1] - 295) * s_d)
    cv2.drawMarker(p3, (pcx, pcy), (0, 255, 255), cv2.MARKER_CROSS, 18, 1)
    tx = int(pcx + 210 * math.sin(math.radians(TWELVE_ANGLE_CW_DEG)))
    ty = int(pcy - 210 * math.cos(math.radians(TWELVE_ANGLE_CW_DEG)))
    cv2.line(p3, (pcx, pcy), (tx, ty), (0, 255, 255), 1, cv2.LINE_AA)
    cv2.putText(p3, '3. DIAL ZOOM: HOUR + MINUTE + SECOND @ 12:00!', (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (255, 240, 180), 1, cv2.LINE_AA)

    # Panel 4: Split view — Left: Hinge seam 2x zoom (open lid over case); Right: Isolated watch_lid_outer & second_hand!
    p4 = np.full((512, 512, 3), (28, 32, 42), np.uint8)
    hinge_crop = render_composite_bg(reassembled_open)[240:440, 240:440]
    p4[40:276, 10:246] = cv2.resize(hinge_crop, (236, 236), interpolation=cv2.INTER_CUBIC)
    cv2.putText(p4, 'Open Hinge Zoom', (14, 294), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (180, 240, 255), 1, cv2.LINE_AA)

    hinge_closed = render_composite_bg(reassembled_closed)[240:440, 240:440]
    p4[40:276, 266:502] = cv2.resize(hinge_closed, (236, 236), interpolation=cv2.INTER_CUBIC)
    cv2.putText(p4, 'Closed Hinge Zoom', (270, 294), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (255, 230, 160), 1, cv2.LINE_AA)

    # Bottom row of Panel 4: isolated second_hand & watch_lid_outer
    sh_im = np.array(Image.open(PARTS_DIR / 'second_hand.png').convert('RGBA'))
    lo_im = np.array(Image.open(PARTS_DIR / 'watch_lid_outer.png').convert('RGBA'))
    for im_s, lbl, ox_s in [(sh_im, 'second_hand (isolated)', 128), (lo_im, 'watch_lid_outer (isolated)', 384)]:
        ih, iw = im_s.shape[:2]
        sc = min(180.0 / max(iw, 1), 175.0 / max(ih, 1))
        nw, nh = max(1, int(iw * sc)), max(1, int(ih * sc))
        rz = cv2.resize(im_s, (nw, nh), interpolation=cv2.INTER_AREA)
        x0 = ox_s - nw // 2
        y0 = 398 - nh // 2
        roi = p4[y0:y0 + nh, x0:x0 + nw].astype(np.float32)
        ga = rz[..., 3:4].astype(np.float32) / 255.0
        p4[y0:y0 + nh, x0:x0 + nw] = np.clip(rz[..., :3] * ga + roi * (1.0 - ga), 0, 255).astype(np.uint8)
        cv2.putText(p4, lbl, (ox_s - 92, 502), cv2.FONT_HERSHEY_SIMPLEX, 0.43, (180, 240, 255), 1, cv2.LINE_AA)
    cv2.putText(p4, '4. HINGE SEAM + NEW V3 MATTE-GOUACHE PARTS', (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.47, (140, 255, 220), 1, cv2.LINE_AA)

    for p in (p1, p2, p3, p4):
        cv2.rectangle(p, (0, 0), (511, 511), (86, 94, 112), 1)
    audit = np.vstack([np.hstack([p1, p2]), np.hstack([p3, p4])])
    Image.fromarray(audit).save(OUT_DIR / 'parts_audit.png')

    # Gallery of all 13 parts (5x3 grid)
    tiles = []
    for name in ORDER:
        im = np.array(Image.open(PARTS_DIR / f'{name}.png').convert('RGBA'))
        tile = np.full((260, 260, 3), (26, 30, 40), np.uint8)
        ih, iw = im.shape[:2]
        sc = min(210.0 / max(iw, 1), 202.0 / max(ih, 1))
        nw, nh = max(1, int(round(iw * sc))), max(1, int(round(ih * sc)))
        rz = cv2.resize(im, (nw, nh), interpolation=cv2.INTER_AREA)
        ox = (260 - nw) // 2
        oy = (244 - nh) // 2 + 16
        roi = tile[oy:oy + nh, ox:ox + nw].astype(np.float32)
        a = rz[..., 3:4].astype(np.float32) / 255.0
        tile[oy:oy + nh, ox:ox + nw] = np.clip(rz[..., :3] * a + roi * (1.0 - a), 0, 255).astype(np.uint8)
        m = meta[name]
        px = int(round(ox + (m['pivot'][0] - m['x']) * sc))
        py = int(round(oy + (m['pivot'][1] - m['y']) * sc))
        cv2.drawMarker(tile, (px, py), (0, 255, 255), cv2.MARKER_CROSS, 12, 1)
        cv2.putText(tile, f'{name} ({iw}x{ih})', (8, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.41, (255, 240, 185), 1, cv2.LINE_AA)
        cv2.rectangle(tile, (0, 0), (259, 259), (74, 82, 98), 1)
        tiles.append(tile)
    while len(tiles) < 15:
        blank = np.full((260, 260, 3), (22, 26, 34), np.uint8)
        cv2.rectangle(blank, (0, 0), (259, 259), (74, 82, 98), 1)
        tiles.append(blank)
    gallery = np.vstack([np.hstack(tiles[r * 5:(r + 1) * 5]) for r in range(3)])
    Image.fromarray(gallery).save(OUT_DIR / 'parts_gallery.png')
    print('Saved V3 out/parts_audit.png & out/parts_gallery.png (13 parts)!')


if __name__ == '__main__':
    main()
