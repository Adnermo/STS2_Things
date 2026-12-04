"""V2 Dual-Face 3D-Flap Modular Part Extraction for ThingsStainedGlassSparrow (彩窗残翼).

Produces 15 clean RGBA parts in `parts/` (plus `parts/meta.json` & `parts/joints.json`) for
Owl Magistrate / Eclipse Devourer V5.5 style symmetric 3D dual-face wing-flapping:
  - ground_shadow   : grounded contact shadow centered at floor ORIGIN=(590, 1140)
  - refract_halo    : cathedral rose-window golden sunburst behind torso (additive, hidden at rest)
  - wing_far_up     : raised 11-o'clock far stained-glass wing behind head/torso (depth shaded, anchored @ (476, 598))
  - wing_far_down   : arched dorsal downstroke far stained-glass wing behind torso (depth shaded, anchored @ (476, 598))
  - tail            : 5-feather leaded tail fan tucked cleanly under rump (2-bone spreading rudder)
  - far_leg         : rear dangling talon (2-bone hip -> ankle)
  - near_leg        : front dangling talon (2-bone hip -> ankle)
  - torso           : leaded stained-glass body + rose-window chest + hidden pewter joint sockets
  - head            : hooded raptor head + neck collar + amber beak + trefoil crest (2-bone gyroscopic neck -> head)
  - wing_near_up    : hero raised up-right near stained-glass wing (anchored @ (580, 558))
  - wing_near_down  : bespoke arched dorsal downstroke near stained-glass wing (anchored @ (580, 558))
  - rose_glow       : GLOW_OF additive cathedral rose-window backlight (attached to torso)
  - eye_glow        : GLOW_OF additive warm amber cabochon eye glint (attached to head)
  - prism_slash     : additive faceted prismatic crescent slash (hidden at rest, flashes on attack/flurry)
"""
from __future__ import annotations

import json
import math
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
SRC_HERO = HERE / "source" / "stained_glass_sparrow_hero_rgba.png"
SRC_WING_DOWN = HERE / "source" / "sparrow_wing_near_down_rgba.png"
PARTS = HERE / "parts"
PARTS.mkdir(parents=True, exist_ok=True)
ARTIFACT_SCRATCH = Path(r"C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch")

W = H = 1200

# Canonical shoulder anchors on 1200x1200 V4 Glory hero canvas
NEAR_SH = (462.0, 565.0)
FAR_SH  = (408.0, 548.0)


def poly_mask(pts: list[tuple[int, int]]) -> np.ndarray:
    m = np.zeros((H, W), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 255)
    return m


def soften_cut(mask: np.ndarray, radius: int = 1) -> np.ndarray:
    if radius <= 0:
        return mask.astype(np.float32) / 255.0
    k = radius * 2 + 1
    return cv2.GaussianBlur(mask.astype(np.float32) / 255.0, (k, k), 0)


def paint_pewter_plug(canvas: np.ndarray, pts: list[tuple[int, int]],
                      fill_rgb=(54, 58, 66), rim_rgb=(28, 30, 36)) -> None:
    m = poly_mask(pts)
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7))
    inner = cv2.erode(m, k, iterations=1)
    rim = (m > 0) & (inner == 0)
    fill = inner > 0
    empty = canvas[..., 3] < 220
    for mask_sel, col in ((fill, fill_rgb), (rim, rim_rgb)):
        sel = mask_sel & empty
        if not np.any(sel):
            continue
        src_a = canvas[sel, 3:4].astype(np.float32) / 255.0
        dst = np.array(col, np.float32)[None, :]
        canvas[sel, :3] = np.clip(
            canvas[sel, :3].astype(np.float32) * src_a + dst * (1.0 - src_a), 0, 255
        ).astype(np.uint8)
        canvas[sel, 3] = 255


def keep_largest_components(rgba: np.ndarray, min_area: int = 120) -> np.ndarray:
    alpha = (rgba[..., 3] > 18).astype(np.uint8)
    n, labels, stats, _ = cv2.connectedComponentsWithStats(alpha, connectivity=8)
    out = rgba.copy()
    for i in range(1, n):
        if stats[i, cv2.CC_STAT_AREA] < min_area:
            out[labels == i] = 0
    return out


def save_part_canvas(name: str, rgba: np.ndarray, meta: dict, pad: int = 8) -> None:
    ys, xs = np.where(rgba[..., 3] > 8)
    assert len(xs) > 0, f"Part {name} is completely empty!"
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = rgba[y0:y1, x0:x1]
    Image.fromarray(crop, "RGBA").save(PARTS / f"{name}.png", optimize=True)
    meta[name] = {"x": x0, "y": y0, "w": x1 - x0, "h": y1 - y0}
    print(f"  {name:16s}: bbox=({x0:4d},{y0:4d}) size={x1-x0:4d}x{y1-y0:4d}")


def save_part_anchored(name: str, img_rgba: np.ndarray, src_anchor: tuple[float, float],
                       hero_anchor: tuple[float, float], meta: dict, pad: int = 6) -> None:
    """Save an external or transformed wing part anchored pixel-exact to `hero_anchor` in 1200x1200 space."""
    ys, xs = np.where(img_rgba[..., 3] > 8)
    assert len(xs) > 0, f"Anchored part {name} is empty!"
    x0 = max(0, int(xs.min()) - pad)
    y0 = max(0, int(ys.min()) - pad)
    x1 = min(img_rgba.shape[1], int(xs.max()) + 1 + pad)
    y1 = min(img_rgba.shape[0], int(ys.max()) + 1 + pad)
    crop = img_rgba[y0:y1, x0:x1]
    Image.fromarray(crop, "RGBA").save(PARTS / f"{name}.png", optimize=True)
    hx = int(round(hero_anchor[0] - (src_anchor[0] - x0)))
    hy = int(round(hero_anchor[1] - (src_anchor[1] - y0)))
    meta[name] = {"x": hx, "y": hy, "w": int(x1 - x0), "h": int(y1 - y0)}
    print(f"  {name:16s}: hero=({hx:4d},{hy:4d}) size={x1-x0:4d}x{y1-y0:4d} anchor={hero_anchor}")


def apply_depth_shade(rgba: np.ndarray, mult=(0.86, 0.89, 0.94)) -> np.ndarray:
    """Subtle atmospheric background-wing depth shading (matches EclipseDevourer far wing)."""
    out = rgba.astype(np.float32)
    out[..., 0] *= mult[0]
    out[..., 1] *= mult[1]
    out[..., 2] *= mult[2]
    return np.clip(out, 0, 255).astype(np.uint8)


def make_ground_shadow() -> np.ndarray:
    canvas = np.zeros((H, W, 4), np.uint8)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = (xx - 520.0) / 168.0
    dy = (yy - 1130.0) / 32.0
    r2 = dx * dx + dy * dy
    a = np.clip(np.exp(-2.1 * r2) * 0.56 * np.clip(1.0 - np.maximum(0.0, r2 - 0.85) * 2.5, 0.0, 1.0), 0.0, 1.0)
    canvas[..., 0] = 14
    canvas[..., 1] = 16
    canvas[..., 2] = 24
    canvas[..., 3] = np.round(a * 255.0).astype(np.uint8)
    return canvas


def make_refract_halo() -> np.ndarray:
    canvas = np.zeros((H, W, 4), np.uint8)
    cx, cy = 475.0, 655.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    dist = np.hypot(dx, dy)
    ang = np.arctan2(dy, dx)

    rays = 0.35 + 0.65 * np.power(np.abs(np.cos(ang * 6.0)), 4.0)
    core = np.exp(-((dist / 135.0) ** 2))
    shafts = np.exp(-((dist / 245.0) ** 2)) * rays * 0.72
    ring = np.exp(-(((dist - 122.0) / 14.0) ** 2)) * 0.62
    falloff = np.clip(1.0 - np.maximum(0.0, dist - 235.0) / 115.0, 0.0, 1.0)
    intensity = np.clip((core * 0.75 + shafts + ring) * falloff, 0.0, 1.0)

    outer = np.clip(dist / 220.0, 0.0, 1.0)
    prism = np.cos(ang * 3.0)
    r = 0.96 - 0.14 * outer + 0.12 * outer * prism
    g = 0.84 - 0.18 * outer - 0.06 * outer * np.sin(ang * 3.0)
    b = 0.68 + 0.24 * outer - 0.16 * outer * prism
    canvas[..., 0] = np.clip(r * 255.0, 0, 255).astype(np.uint8)
    canvas[..., 1] = np.clip(g * 255.0, 0, 255).astype(np.uint8)
    canvas[..., 2] = np.clip(b * 255.0, 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(intensity * 235.0, 0, 255).astype(np.uint8)
    return canvas


def make_eye_glow() -> np.ndarray:
    canvas = np.zeros((H, W, 4), np.uint8)
    cx, cy = 306.0, 526.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dist = np.hypot((xx - cx) / 17.0, (yy - cy) / 14.0)
    glow = np.exp(-2.4 * dist * dist) * np.clip(1.0 - np.maximum(0.0, dist - 1.3) * 2.0, 0.0, 1.0)
    core = np.exp(-7.5 * dist * dist)
    canvas[..., 0] = np.clip(255.0 * (0.95 + 0.05 * core), 0, 255).astype(np.uint8)
    canvas[..., 1] = np.clip(182.0 + 62.0 * core, 0, 255).astype(np.uint8)
    canvas[..., 2] = np.clip(64.0 + 120.0 * core, 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(glow * 190.0, 0, 255).astype(np.uint8)
    return canvas


def make_rose_glow() -> np.ndarray:
    canvas = np.zeros((H, W, 4), np.uint8)
    cx, cy = 382.0, 692.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dist = np.hypot((xx - cx) / 56.0, (yy - cy) / 62.0)
    ang = np.arctan2(yy - cy, xx - cx)
    petals = 0.72 + 0.28 * np.cos(ang * 6.0)
    glow = np.exp(-1.6 * dist * dist) * petals * np.clip(1.0 - np.maximum(0.0, dist - 1.35) * 2.0, 0.0, 1.0)
    core = np.exp(-5.0 * dist * dist)
    canvas[..., 0] = np.clip(245.0 + 10.0 * core, 0, 255).astype(np.uint8)
    canvas[..., 1] = np.clip(115.0 + 120.0 * core, 0, 255).astype(np.uint8)
    canvas[..., 2] = np.clip(145.0 + 75.0 * core, 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(glow * 215.0, 0, 255).astype(np.uint8)
    return canvas


def make_prism_slash() -> np.ndarray:
    canvas = np.zeros((H, W, 4), np.uint8)
    cx, cy = 355.0, 565.0
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    r = np.hypot(dx, dy)
    ang_left = np.arctan2(dy, -dx)
    arc_t = (ang_left + 1.05) / 2.10
    in_arc = np.clip(np.sin(np.clip(arc_t, 0.0, 1.0) * math.pi), 0.0, 1.0)
    in_arc = np.where((arc_t >= 0.0) & (arc_t <= 1.0), np.power(in_arc, 0.65), 0.0)

    r_outer = 248.0 - 22.0 * (ang_left ** 2)
    thickness = 46.0 * in_arc + 6.0
    dr = r_outer - r
    blade = np.where(
        (dr >= 0.0) & (dr <= thickness),
        np.exp(-((dr / np.maximum(thickness * 0.42, 4.0)) ** 2)),
        0.0,
    )
    dr2 = (r_outer - 28.0) - r
    ribbon = np.where(
        (dr2 >= 0.0) & (dr2 <= thickness * 0.65),
        0.55 * np.exp(-((dr2 / np.maximum(thickness * 0.28, 4.0)) ** 2)),
        0.0,
    )
    alpha = np.clip((blade + ribbon) * in_arc, 0.0, 1.0)
    white_core = np.clip(np.exp(-((dr / 9.5) ** 2)) * in_arc, 0.0, 1.0)
    cr = np.clip(0.98 - 0.58 * np.clip(arc_t, 0.0, 1.0) + 0.55 * white_core, 0.0, 1.0)
    cg = np.clip(0.55 + 0.38 * np.sin(np.clip(arc_t, 0.0, 1.0) * math.pi) + 0.52 * white_core, 0.0, 1.0)
    cb = np.clip(0.30 + 0.70 * np.clip(arc_t, 0.0, 1.0) + 0.42 * white_core, 0.0, 1.0)
    canvas[..., 0] = np.clip(cr * 255.0, 0, 255).astype(np.uint8)
    canvas[..., 1] = np.clip(cg * 255.0, 0, 255).astype(np.uint8)
    canvas[..., 2] = np.clip(cb * 255.0, 0, 255).astype(np.uint8)
    canvas[..., 3] = np.clip(alpha * 245.0, 0, 255).astype(np.uint8)
    return canvas


def extract_all() -> None:
    src = np.asarray(Image.open(SRC_HERO).convert("RGBA"))
    assert src.shape == (H, W, 4)

    # 1. Segment V4 Glory hero creature parts cleanly along weathered bronze/pewter lead seams
    m_near_wing = poly_mask([
        (434, 582), (448, 540), (492, 482), (522, 412), (546, 342),
        (658, 245), (885, 98),  (922, 120), (908, 255), (838, 398),
        (736, 545), (650, 658), (598, 672), (552, 652), (504, 622),
        (456, 610), (432, 596),
    ])
    m_head = poly_mask([
        (165, 420), (312, 420), (344, 446), (370, 444), (394, 410),
        (408, 448), (428, 490), (446, 520), (406, 568), (356, 610),
        (316, 625), (288, 622), (242, 592), (165, 588),
    ])
    m_far_wing_old = poly_mask([
        (312, 98),  (510, 98),  (510, 480), (448, 520), (428, 490),
        (408, 448), (394, 410), (370, 444), (344, 446), (312, 420),
    ])
    m_tail = poly_mask([
        (648, 730), (835, 795), (1020, 895), (1005, 955), (838, 922),
        (832, 1045), (775, 1035), (618, 818), (642, 774),
    ])
    m_far_leg = poly_mask([
        (435, 800), (522, 796), (512, 838), (500, 888), (435, 888),
    ])
    m_near_leg = poly_mask([
        (522, 796), (602, 790), (596, 896), (500, 896), (512, 838),
    ])
    excl = np.maximum.reduce([m_near_wing, m_head, m_far_wing_old, m_tail, m_far_leg, m_near_leg])
    torso_box = poly_mask([
        (292, 522), (695, 522), (710, 825), (442, 825), (292, 755)
    ])
    m_torso = cv2.bitwise_and(255 - excl, torso_box)

    def cut_part(mask: np.ndarray, soft_r: int = 1, min_area: int = 150) -> np.ndarray:
        out = src.copy()
        w = soften_cut(mask, soft_r)
        out[..., 3] = np.clip(np.round(out[..., 3].astype(np.float32) * w), 0, 255).astype(np.uint8)
        out[out[..., 3] < 8] = 0
        return keep_largest_components(out, min_area=min_area)

    p_wing_near_up = cut_part(m_near_wing, soft_r=1, min_area=400)
    p_head = cut_part(m_head, soft_r=1, min_area=300)
    p_tail = cut_part(m_tail, soft_r=1, min_area=300)
    p_far_leg = cut_part(m_far_leg, soft_r=1, min_area=120)
    p_near_leg = cut_part(m_near_leg, soft_r=1, min_area=120)
    p_torso = cut_part(m_torso, soft_r=1, min_area=500)

    # Overlap plugs behind joints (tucked cleanly inside smooth back contour matching V4 Glory hero!)
    paint_pewter_plug(p_torso, [
        (438, 552), (492, 574), (534, 618), (512, 636), (452, 602)
    ], fill_rgb=(112, 74, 86), rim_rgb=(66, 56, 52))
    paint_pewter_plug(p_torso, [
        (305, 612), (355, 575), (425, 525), (450, 540), (402, 598), (338, 628)
    ], fill_rgb=(104, 72, 86), rim_rgb=(64, 56, 52))
    paint_pewter_plug(p_tail, [
        (612, 765), (658, 748), (675, 795), (625, 815)
    ], fill_rgb=(122, 62, 70), rim_rgb=(58, 52, 50))
    paint_pewter_plug(p_far_leg, [
        (485, 785), (528, 785), (522, 812), (482, 812)
    ], fill_rgb=(118, 86, 46), rim_rgb=(64, 50, 32))
    paint_pewter_plug(p_near_leg, [
        (548, 782), (594, 782), (590, 812), (546, 812)
    ], fill_rgb=(118, 86, 46), rim_rgb=(64, 50, 32))
    paint_pewter_plug(p_wing_near_up, [
        (444, 562), (464, 546), (486, 568), (466, 588)
    ], fill_rgb=(142, 114, 56), rim_rgb=(68, 56, 36))

    # 2. Build `wing_far_up`: depth-shaded mirror of hero `wing_near_up` (scaled 0.80, rotated upward
    #    toward 10:45-11 o'clock!) pinned dead-on FAR_SH=(396, 530) BEHIND torso & head!
    mir_up = cv2.flip(p_wing_near_up, 1)
    mir_sh = (W - 1.0 - NEAR_SH[0], NEAR_SH[1])
    sc_far_up = 0.80
    rot_far_up_deg = -14.0
    M_fu = cv2.getRotationMatrix2D(mir_sh, rot_far_up_deg, sc_far_up)
    M_fu[0, 2] += 600.0 - mir_sh[0]
    M_fu[1, 2] += 600.0 - mir_sh[1]
    wfu_img = cv2.warpAffine(mir_up, M_fu, (1200, 1200), flags=cv2.INTER_AREA,
                             borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
    wfu_img = apply_depth_shade(wfu_img, (0.86, 0.89, 0.94))

    def map_fu(pt_near_up: tuple[float, float]) -> list[float]:
        mx, my = (W - 1.0 - pt_near_up[0]), pt_near_up[1]
        vx = M_fu[0, 0] * mx + M_fu[0, 1] * my + M_fu[0, 2] - 600.0
        vy = M_fu[1, 0] * mx + M_fu[1, 1] * my + M_fu[1, 2] - 600.0
        return [round(FAR_SH[0] + vx, 1), round(FAR_SH[1] + vy, 1)]

    # 3. Build `wing_near_down`: bespoke V4 Glory stained-glass dorsal downstroke wing
    #    scaled 0.62 and pinned dead-on NEAR_SH=(462, 565)!
    wd_raw = np.asarray(Image.open(SRC_WING_DOWN).convert("RGBA"))
    sc_nd = 0.62
    nd_w, nd_h = int(round(wd_raw.shape[1] * sc_nd)), int(round(wd_raw.shape[0] * sc_nd))
    wd_near = cv2.resize(wd_raw, (nd_w, nd_h), interpolation=cv2.INTER_AREA)
    wd_sh_src = (122.0, 278.0)
    wd_near_sh = (wd_sh_src[0] * (nd_w / wd_raw.shape[1]), wd_sh_src[1] * (nd_h / wd_raw.shape[0]))

    def map_nd(pt_src: tuple[float, float]) -> list[float]:
        sx = nd_w / wd_raw.shape[1]
        sy = nd_h / wd_raw.shape[0]
        return [round(NEAR_SH[0] + (pt_src[0] - wd_sh_src[0]) * sx, 1),
                round(NEAR_SH[1] + (pt_src[1] - wd_sh_src[1]) * sy, 1)]

    # 4. Build `wing_far_down`: mirrored, scaled 0.51 (~0.82x depth perspective), depth-shaded twin of
    #    `wing_near_down`, pinned dead-on FAR_SH=(396, 530) BEHIND torso!
    sc_fd = 0.51
    fd_w, fd_h = int(round(wd_raw.shape[1] * sc_fd)), int(round(wd_raw.shape[0] * sc_fd))
    wd_far = cv2.resize(cv2.flip(wd_raw, 1), (fd_w, fd_h), interpolation=cv2.INTER_AREA)
    wd_far = apply_depth_shade(wd_far, (0.86, 0.89, 0.94))
    wd_far_sh_src = (wd_raw.shape[1] - 1.0 - wd_sh_src[0], wd_sh_src[1])
    wd_far_sh = (wd_far_sh_src[0] * (fd_w / wd_raw.shape[1]), wd_far_sh_src[1] * (fd_h / wd_raw.shape[0]))

    def map_fd(pt_src: tuple[float, float]) -> list[float]:
        sx = fd_w / wd_raw.shape[1]
        sy = fd_h / wd_raw.shape[0]
        return [round(FAR_SH[0] - (pt_src[0] - wd_sh_src[0]) * sx, 1),
                round(FAR_SH[1] + (pt_src[1] - wd_sh_src[1]) * sy, 1)]

    # Record pixel-exact mapped joint coordinates for rigdef.py!
    # V4 Glory Near-up landmarks in 1200x1200:
    nu_elbow = (540.0, 445.0)
    nu_sec   = (635.0, 575.0)
    nu_wrist = (620.0, 325.0)
    nu_p1    = (845.0, 175.0)
    nu_p2    = (825.0, 290.0)
    nu_p3    = (750.0, 415.0)

    # V4 Glory Near-down landmarks in 1024x1024 source:
    nd_elbow_s = (305.0, 275.0)
    nd_sec_s   = (265.0, 565.0)
    nd_wrist_s = (435.0, 215.0)
    nd_p1_s    = (885.0, 775.0)
    nd_p2_s    = (780.0, 795.0)
    nd_p3_s    = (625.0, 755.0)

    joints = {
        "wing_near_up": {
            "sh": list(NEAR_SH),
            "elbow": list(nu_elbow),
            "sec": list(nu_sec),
            "wrist": list(nu_wrist),
            "p1": list(nu_p1),
            "p2": list(nu_p2),
            "p3": list(nu_p3),
        },
        "wing_far_up": {
            "sh": list(FAR_SH),
            "wrist": map_fu(nu_wrist),
            "p1": map_fu(nu_p1),
            "p2": map_fu(nu_p2),
            "p3": map_fu(nu_p3),
        },
        "wing_near_down": {
            "sh": list(NEAR_SH),
            "base": map_nd(nd_elbow_s),
            "sec": map_nd(nd_sec_s),
            "wrist": map_nd(nd_wrist_s),
            "p1": map_nd(nd_p1_s),
            "p2": map_nd(nd_p2_s),
            "p3": map_nd(nd_p3_s),
        },
        "wing_far_down": {
            "sh": list(FAR_SH),
            "base": map_fd(nd_elbow_s),
            "sec": map_fd(nd_sec_s),
            "wrist": map_fd(nd_wrist_s),
            "p1": map_fd(nd_p1_s),
            "p2": map_fd(nd_p2_s),
            "p3": map_fd(nd_p3_s),
        },
    }

    meta: dict = {}
    print("Saving V2 dual-face stained-glass sparrow parts:")
    save_part_canvas("ground_shadow", make_ground_shadow(), meta, pad=4)
    save_part_canvas("refract_halo", make_refract_halo(), meta, pad=4)
    save_part_anchored("wing_far_up", wfu_img, (600.0, 600.0), FAR_SH, meta, pad=6)
    save_part_anchored("wing_far_down", wd_far, wd_far_sh, FAR_SH, meta, pad=6)
    save_part_canvas("tail", p_tail, meta, pad=8)
    save_part_canvas("far_leg", p_far_leg, meta, pad=8)
    save_part_canvas("near_leg", p_near_leg, meta, pad=8)
    save_part_canvas("torso", p_torso, meta, pad=8)
    save_part_canvas("head", p_head, meta, pad=8)
    save_part_canvas("wing_near_up", p_wing_near_up, meta, pad=8)
    save_part_anchored("wing_near_down", wd_near, wd_near_sh, NEAR_SH, meta, pad=6)
    save_part_canvas("eye_glow", make_eye_glow(), meta, pad=4)
    save_part_canvas("rose_glow", make_rose_glow(), meta, pad=4)
    save_part_canvas("prism_slash", make_prism_slash(), meta, pad=6)

    (PARTS / "meta.json").write_text(json.dumps(meta, indent=2), encoding="utf-8")
    (PARTS / "joints.json").write_text(json.dumps(joints, indent=2), encoding="utf-8")

    # Render Dual-Pose Anchor Audit Sheet (Pose A: V-Upstroke Fit | Pose B: Inverted-V Downstroke Dome Fit)
    def composite_pose(part_names: list[str], title: str) -> Image.Image:
        canvas = Image.new("RGBA", (W, H), (26, 29, 40, 255))
        for pn in part_names:
            im = Image.open(PARTS / f"{pn}.png").convert("RGBA")
            m = meta[pn]
            # Handle potential slight negative offset safely
            tmp = Image.new("RGBA", (W, H), (0, 0, 0, 0))
            tmp.paste(im, (m["x"], m["y"]))
            canvas = Image.alpha_composite(canvas, tmp)
        rgb = canvas.convert("RGB")
        dr = ImageDraw.Draw(rgb)
        for sx, sy, col in [(NEAR_SH[0], NEAR_SH[1], (255, 220, 80)), (FAR_SH[0], FAR_SH[1], (90, 240, 255))]:
            dr.ellipse([sx - 8, sy - 8, sx + 8, sy + 8], outline=col, width=2)
            dr.line([sx - 14, sy, sx + 14, sy], fill=col, width=2)
            dr.line([sx, sy - 14, sx, sy + 14], fill=col, width=2)
        dr.text((18, 16), title, fill=(255, 240, 185))
        return rgb

    pose_up = composite_pose(
        ["ground_shadow", "wing_far_up", "tail", "far_leg", "near_leg", "torso", "head", "wing_near_up"],
        "POSE A: V-UPSTROKE APEX (wing_far_up + wing_near_up)",
    )
    pose_dn = composite_pose(
        ["ground_shadow", "wing_far_down", "tail", "far_leg", "near_leg", "torso", "head", "wing_near_down"],
        "POSE B: INVERTED-V DORSAL DOWNSTROKE (wing_far_down + wing_near_down)",
    )
    board = Image.new("RGB", (1400, 700), (18, 20, 28))
    board.paste(pose_up.resize((700, 700), Image.Resampling.LANCZOS), (0, 0))
    board.paste(pose_dn.resize((700, 700), Image.Resampling.LANCZOS), (700, 0))
    ARTIFACT_SCRATCH.mkdir(parents=True, exist_ok=True)
    out_audit = ARTIFACT_SCRATCH / "sparrow_v2_dual_wing_audit.png"
    board.save(out_audit)
    print(f"Saved V2 dual-wing anchor audit -> {out_audit}")
    print("Mapped joints:", json.dumps(joints, indent=2))


if __name__ == "__main__":
    extract_all()
