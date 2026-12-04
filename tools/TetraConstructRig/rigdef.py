"""V3 59-Bone 100% SOLID Monolith + Continuous 3D Extrusion + Floor-Locked 2-Bone IK Rig.

Zero hollow cardboard shells:
  - Removed `hexa_under` / `hexa_under_b` hollow interior backing completely.
  - Removed hollow backing triangle from `tetra_base` (clean solid lower bevel rim only).
  - Tetra (A, L, F, R) & Hexa (TL, TB, TR, TF, BL, BF, BR) share exact planar corner weights so
    every stone face stays 100% airtight solid under 3D rotation AND continuous pyramid->cube extrusion!
  - Added 2 thick 3-plane solid stone boulders (`chunk_1`, `chunk_2`) + hairline solid-stone
    molten fracture veins (`fracture_veins`) for heavy solid collapse, reforging & shatter!
"""
from __future__ import annotations

import math
import numpy as np

NAME = 'tetra_construct'
ORIGIN = (512, 982)
VIEW = dict(scale=0.36, W=680, H=440, ox=340, oy=390)

ORDER = [
    # Floor impact dust (behind legs & body base)
    'dust_l',
    'dust_r',
    # Phase 1: 100% SOLID Tetra Form (Cool Slate-Teal 4-Faced Monolith)
    'tetra_leg_br',
    'tetra_leg_l',
    'tetra_leg_r',
    'tetra_base',
    'tetra_leg_fl',
    'tetra_face_right',
    'tetra_face_left',
    # Phase 2: 100% SOLID Hexa Form (Warm Terracotta-Ochre 6-Faced Monolith — NO hollow cavity!)
    'hexa_leg_bl',
    'hexa_leg_l',
    'hexa_leg_r',
    'hexa_leg_fr',
    'hexa_face_right',
    'hexa_face_front',
    'hexa_face_top',
    # Solid Stone Boulders & Angular Chips (in front of body)
    'chunk_1',
    'chunk_2',
    'crumb_1',
    'crumb_2',
    'crumb_3',
    'crumb_4',
    # Additive Solid-Stone Fracture Veins, Forge Flare & Armor Sheen
    'fracture_veins',
    'refold_glow',
    'plating_sheen',
]

GLOW_OF = {}
GLOW_ALPHA = 0.90
GLOW_SCALE = 0.5

ADDITIVE_SLOTS = {
    'fracture_veins',
    'refold_glow',
    'plating_sheen',
}

TETRA_SLOTS = (
    'tetra_leg_br',
    'tetra_leg_l',
    'tetra_leg_r',
    'tetra_base',
    'tetra_leg_fl',
    'tetra_face_right',
    'tetra_face_left',
)

HEXA_SLOTS = (
    'hexa_leg_bl',
    'hexa_leg_l',
    'hexa_leg_r',
    'hexa_leg_fr',
    'hexa_face_right',
    'hexa_face_front',
    'hexa_face_top',
)

VFX_SLOTS = (
    'dust_l',
    'dust_r',
    'chunk_1',
    'chunk_2',
    'crumb_1',
    'crumb_2',
    'crumb_3',
    'crumb_4',
    'fracture_veins',
    'refold_glow',
    'plating_sheen',
)

HIDDEN_AT_REST = HEXA_SLOTS + VFX_SLOTS
FORCE_RGBA_SLOTS = TETRA_SLOTS + HEXA_SLOTS + VFX_SLOTS

CHAINS = {}

SPACING = {name: 34 for name in ORDER}
for leg_s in ('tetra_leg_l', 'tetra_leg_fl', 'tetra_leg_br', 'tetra_leg_r',
              'hexa_leg_l', 'hexa_leg_fr', 'hexa_leg_bl', 'hexa_leg_r'):
    SPACING[leg_s] = 22
for vfx_s in VFX_SLOTS:
    SPACING[vfx_s] = 1000  # Clean 2-triangle rigid quads for all VFX & debris!

# Exact 3D Facet Corner Source Pixel Anchors
T_A = (494.0, 70.0)
T_L = (102.0, 682.0)
T_F = (366.0, 784.0)
T_R = (932.0, 690.0)

H_TL = (122.0, 166.0)
H_TB = (562.0, 95.0)
H_TR = (882.0, 198.0)
H_TF = (400.0, 290.0)
H_BL = (122.0, 724.0)
H_BF = (400.0, 830.0)
H_BR = (884.0, 748.0)

# 2-Bone Leg Joint Geometry: (hip_px, knee_px, foot_tip_px, bend_sign)
TETRA_LEGS = {
    't_l':  ('t_leg_l_up',  't_leg_l_lo',  (182.0, 756.0), (168.0, 836.0), (212.0, 916.0), -1.0),
    't_fl': ('t_leg_fl_up', 't_leg_fl_lo', (402.0, 832.0), (380.0, 908.0), (408.0, 982.0), -1.0),
    't_br': ('t_leg_br_up', 't_leg_br_lo', (600.0, 800.0), (622.0, 850.0), (596.0, 898.0), +1.0),
    't_r':  ('t_leg_r_up',  't_leg_r_lo',  (822.0, 758.0), (842.0, 842.0), (802.0, 926.0), +1.0),
}

HEXA_LEGS = {
    'h_l':  ('h_leg_l_up',  'h_leg_l_lo',  (182.0, 755.0), (166.0, 834.0), (208.0, 914.0), -1.0),
    'h_fr': ('h_leg_fr_up', 'h_leg_fr_lo', (402.0, 834.0), (380.0, 910.0), (408.0, 984.0), -1.0),
    'h_bl': ('h_leg_bl_up', 'h_leg_bl_lo', (598.0, 800.0), (620.0, 848.0), (595.0, 896.0), +1.0),
    'h_r':  ('h_leg_r_up',  'h_leg_r_lo',  (818.0, 764.0), (838.0, 844.0), (800.0, 922.0), +1.0),
}

# 59 Bones (source pixel coords -> Spine Y-up via ORIGIN = (512, 982))
BONES = [
    ('root', None, ORIGIN),
    ('body_hub', 'root', (512, 560)),

    # --- SOLID Tetra Sub-Skeleton (Phase 1) ---
    ('tetra_root', 'body_hub', (512, 560)),
    ('tetra_base_b', 'tetra_root', (495, 748)),
    ('tb_l', 'tetra_base_b', T_L),
    ('tb_f', 'tetra_base_b', T_F),
    ('tb_r', 'tetra_base_b', T_R),

    ('tetra_face_l_b', 'tetra_root', (320, 512)),
    ('tfl_a', 'tetra_face_l_b', T_A),
    ('tfl_l', 'tetra_face_l_b', T_L),
    ('tfl_f', 'tetra_face_l_b', T_F),

    ('tetra_face_r_b', 'tetra_root', (600, 512)),
    ('tfr_a', 'tetra_face_r_b', T_A),
    ('tfr_f', 'tetra_face_r_b', T_F),
    ('tfr_r', 'tetra_face_r_b', T_R),

    # Tetra 4 Articulated 2-Bone Stilt Legs (children of tetra_base_b)
    ('t_leg_l_up',  'tetra_base_b', TETRA_LEGS['t_l'][2]),
    ('t_leg_l_lo',  't_leg_l_up',   TETRA_LEGS['t_l'][3]),
    ('t_leg_fl_up', 'tetra_base_b', TETRA_LEGS['t_fl'][2]),
    ('t_leg_fl_lo', 't_leg_fl_up',  TETRA_LEGS['t_fl'][3]),
    ('t_leg_br_up', 'tetra_base_b', TETRA_LEGS['t_br'][2]),
    ('t_leg_br_lo', 't_leg_br_up',  TETRA_LEGS['t_br'][3]),
    ('t_leg_r_up',  'tetra_base_b', TETRA_LEGS['t_r'][2]),
    ('t_leg_r_lo',  't_leg_r_up',   TETRA_LEGS['t_r'][3]),

    # --- SOLID Hexa Sub-Skeleton (Phase 2 — zero hollow core bone!) ---
    ('hexa_root', 'body_hub', (512, 560)),

    ('hexa_face_t_b', 'hexa_root', (495, 200)),
    ('hft_tl', 'hexa_face_t_b', H_TL),
    ('hft_tb', 'hexa_face_t_b', H_TB),
    ('hft_tr', 'hexa_face_t_b', H_TR),
    ('hft_tf', 'hexa_face_t_b', H_TF),

    ('hexa_face_f_b', 'hexa_root', (265, 520)),
    ('hff_tl', 'hexa_face_f_b', H_TL),
    ('hff_tf', 'hexa_face_f_b', H_TF),
    ('hff_bf', 'hexa_face_f_b', H_BF),
    ('hff_bl', 'hexa_face_f_b', H_BL),

    ('hexa_face_r_b', 'hexa_root', (640, 515)),
    ('hfr_tf', 'hexa_face_r_b', H_TF),
    ('hfr_tr', 'hexa_face_r_b', H_TR),
    ('hfr_br', 'hexa_face_r_b', H_BR),
    ('hfr_bf', 'hexa_face_r_b', H_BF),

    # Hexa 4 Articulated 2-Bone Stilt Legs (children of hexa_root)
    ('h_leg_l_up',  'hexa_root',  HEXA_LEGS['h_l'][2]),
    ('h_leg_l_lo',  'h_leg_l_up', HEXA_LEGS['h_l'][3]),
    ('h_leg_fr_up', 'hexa_root',  HEXA_LEGS['h_fr'][2]),
    ('h_leg_fr_lo', 'h_leg_fr_up', HEXA_LEGS['h_fr'][3]),
    ('h_leg_bl_up', 'hexa_root',  HEXA_LEGS['h_bl'][2]),
    ('h_leg_bl_lo', 'h_leg_bl_up', HEXA_LEGS['h_bl'][3]),
    ('h_leg_r_up',  'hexa_root',  HEXA_LEGS['h_r'][2]),
    ('h_leg_r_lo',  'h_leg_r_up', HEXA_LEGS['h_r'][3]),

    # --- Tactile World-Space Floor Dust & Solid Stone Boulders / Chips ---
    ('fx_dust_l_b',   'root', (360, 976)),
    ('fx_dust_r_b',   'root', (664, 976)),
    ('fx_chunk_1_b',  'root', (512, 960)),
    ('fx_chunk_2_b',  'root', (512, 960)),
    ('fx_crumb_1_b',  'root', (512, 960)),
    ('fx_crumb_2_b',  'root', (512, 960)),
    ('fx_crumb_3_b',  'root', (512, 960)),
    ('fx_crumb_4_b',  'root', (512, 960)),

    # --- Additive Solid Fracture, Forge Flare & Armor Glint Anchors ---
    ('fx_fracture_b', 'body_hub', (472, 480)),
    ('fx_refold_b',   'body_hub', (512, 520)),
    ('fx_plating_b',  'body_hub', (512, 520)),
]

SKIN = {
    'dust_l':           [('fx_dust_l_b', (360, 976), (240, 940))],
    'dust_r':           [('fx_dust_r_b', (664, 976), (784, 940))],
    'tetra_leg_l':      [('t_leg_l_up',  TETRA_LEGS['t_l'][2],  TETRA_LEGS['t_l'][3]),
                         ('t_leg_l_lo',  TETRA_LEGS['t_l'][3],  TETRA_LEGS['t_l'][4])],
    'tetra_leg_fl':     [('t_leg_fl_up', TETRA_LEGS['t_fl'][2], TETRA_LEGS['t_fl'][3]),
                         ('t_leg_fl_lo', TETRA_LEGS['t_fl'][3], TETRA_LEGS['t_fl'][4])],
    'tetra_leg_br':     [('t_leg_br_up', TETRA_LEGS['t_br'][2], TETRA_LEGS['t_br'][3]),
                         ('t_leg_br_lo', TETRA_LEGS['t_br'][3], TETRA_LEGS['t_br'][4])],
    'tetra_leg_r':      [('t_leg_r_up',  TETRA_LEGS['t_r'][2],  TETRA_LEGS['t_r'][3]),
                         ('t_leg_r_lo',  TETRA_LEGS['t_r'][3],  TETRA_LEGS['t_r'][4])],
    'tetra_base':       [('tetra_base_b', (495, 748), (495, 640))],
    'tetra_face_right': [('tetra_face_r_b', (600, 512), (760, 620))],
    'tetra_face_left':  [('tetra_face_l_b', (320, 512), (180, 620))],

    'hexa_leg_l':       [('h_leg_l_up',  HEXA_LEGS['h_l'][2],  HEXA_LEGS['h_l'][3]),
                         ('h_leg_l_lo',  HEXA_LEGS['h_l'][3],  HEXA_LEGS['h_l'][4])],
    'hexa_leg_fr':      [('h_leg_fr_up', HEXA_LEGS['h_fr'][2], HEXA_LEGS['h_fr'][3]),
                         ('h_leg_fr_lo', HEXA_LEGS['h_fr'][3], HEXA_LEGS['h_fr'][4])],
    'hexa_leg_bl':      [('h_leg_bl_up', HEXA_LEGS['h_bl'][2], HEXA_LEGS['h_bl'][3]),
                         ('h_leg_bl_lo', HEXA_LEGS['h_bl'][3], HEXA_LEGS['h_bl'][4])],
    'hexa_leg_r':       [('h_leg_r_up',  HEXA_LEGS['h_r'][2],  HEXA_LEGS['h_r'][3]),
                         ('h_leg_r_lo',  HEXA_LEGS['h_r'][3],  HEXA_LEGS['h_r'][4])],
    'hexa_face_right':  [('hexa_face_r_b', (640, 515), (820, 515))],
    'hexa_face_front':  [('hexa_face_f_b', (265, 520), (160, 520))],
    'hexa_face_top':    [('hexa_face_t_b', (495, 200), (495, 110))],

    'chunk_1':          [('fx_chunk_1_b', (512, 960), (512, 910))],
    'chunk_2':          [('fx_chunk_2_b', (512, 960), (512, 910))],
    'crumb_1':          [('fx_crumb_1_b', (512, 960), (512, 930))],
    'crumb_2':          [('fx_crumb_2_b', (512, 960), (512, 930))],
    'crumb_3':          [('fx_crumb_3_b', (512, 960), (512, 930))],
    'crumb_4':          [('fx_crumb_4_b', (512, 960), (512, 930))],
    'fracture_veins':   [('fx_fracture_b', (472, 480), (472, 260))],
    'refold_glow':      [('fx_refold_b', (512, 520), (512, 320))],
    'plating_sheen':    [('fx_plating_b', (512, 520), (512, 320))],
}


# =====================================================================
# EXACT PLANAR BARYCENTRIC & BILINEAR CORNER WEIGHTING
# =====================================================================
def _barycentric_weights(points: np.ndarray, p0, p1, p2, b0: str, b1: str, b2: str):
    """Exact affine barycentric weights on triangle (p0, p1, p2) -> keeps stone edges 100% straight!"""
    v0 = np.array(p1, float) - np.array(p0, float)
    v1 = np.array(p2, float) - np.array(p0, float)
    det = v0[0] * v1[1] - v1[0] * v0[1]
    out = []
    for pt in points:
        vp = pt - np.array(p0, float)
        w1 = (vp[0] * v1[1] - v1[0] * vp[1]) / det
        w2 = (v0[0] * vp[1] - vp[0] * v0[1]) / det
        w0 = 1.0 - w1 - w2
        ws = [max(0.0, float(w0)), max(0.0, float(w1)), max(0.0, float(w2))]
        s = sum(ws)
        ws = [1.0, 0.0, 0.0] if s < 1e-9 else [w / s for w in ws]
        wl = [(b, w) for b, w in zip((b0, b1, b2), ws) if w > 0.002]
        s2 = sum(w for _, w in wl)
        out.append([(b, w / s2) for b, w in wl])
    return out


def _bilinear_quad_weights(points: np.ndarray, p00, p10, p11, p01, b00: str, b10: str, b11: str, b01: str):
    """Exact inverse-bilinear weights on convex planar quad (p00, p10, p11, p01) via 2D Newton solve."""
    q00 = np.array(p00, float)
    q10 = np.array(p10, float)
    q11 = np.array(p11, float)
    q01 = np.array(p01, float)
    out = []
    for pt in points:
        u, v = 0.5, 0.5
        for _ in range(6):
            f = (1 - u) * (1 - v) * q00 + u * (1 - v) * q10 + u * v * q11 + (1 - u) * v * q01 - pt
            du = -(1 - v) * q00 + (1 - v) * q10 + v * q11 - v * q01
            dv = -(1 - u) * q00 - u * q10 + u * q11 + (1 - u) * q01
            J = np.array([[du[0], dv[0]], [du[1], dv[1]]])
            det = J[0, 0] * J[1, 1] - J[0, 1] * J[1, 0]
            if abs(det) < 1e-8:
                break
            u -= (J[1, 1] * f[0] - J[0, 1] * f[1]) / det
            v -= (-J[1, 0] * f[0] + J[0, 0] * f[1]) / det
        u = max(0.0, min(1.0, float(u)))
        v = max(0.0, min(1.0, float(v)))
        raw = [
            (b00, (1.0 - u) * (1.0 - v)),
            (b10, u * (1.0 - v)),
            (b11, u * v),
            (b01, (1.0 - u) * v),
        ]
        wl = [(b, w) for b, w in raw if w > 0.002]
        s = sum(w for _, w in wl)
        out.append([(b, w / s) for b, w in wl])
    return out


def _leg_2bone_weights(points: np.ndarray, b_up: str, b_lo: str, hip_px, knee_px, tip_px):
    """Smooth 1D axial joint blend along a 2-bone tapered stilt leg."""
    h_p = np.array(hip_px, float)
    k_p = np.array(knee_px, float)
    t_p = np.array(tip_px, float)
    axis = t_p - h_p
    alen = max(float(np.linalg.norm(axis)), 1e-6)
    u_axis = axis / alen
    k_proj = float(np.dot(k_p - h_p, u_axis))
    band = 26.0
    out = []
    for pt in points:
        s = float(np.dot(pt - h_p, u_axis))
        t_val = max(0.0, min(1.0, (s - (k_proj - band)) / (2.0 * band)))
        w_lo = t_val * t_val * (3.0 - 2.0 * t_val)
        w_up = 1.0 - w_lo
        wl = []
        if w_up > 0.004:
            wl.append((b_up, w_up))
        if w_lo > 0.004:
            wl.append((b_lo, w_lo))
        tot = sum(w for _, w in wl)
        out.append([(b, w / tot) for b, w in wl])
    return out


def weights(name: str, points):
    pts = np.asarray(points, float)
    # 1. SOLID Tetra planar 3D facets
    if name == 'tetra_face_left':
        return _barycentric_weights(pts, T_A, T_L, T_F, 'tfl_a', 'tfl_l', 'tfl_f')
    if name == 'tetra_face_right':
        return _barycentric_weights(pts, T_A, T_F, T_R, 'tfr_a', 'tfr_f', 'tfr_r')
    if name == 'tetra_base':
        # Solid lower bevel rim welded directly to L, F, R
        return _barycentric_weights(pts, T_L, T_F, T_R, 'tb_l', 'tb_f', 'tb_r')

    # 2. SOLID Hexa planar 3D quad faces
    if name == 'hexa_face_top':
        return _bilinear_quad_weights(pts, H_TL, H_TB, H_TR, H_TF, 'hft_tl', 'hft_tb', 'hft_tr', 'hft_tf')
    if name == 'hexa_face_front':
        return _bilinear_quad_weights(pts, H_TL, H_TF, H_BF, H_BL, 'hff_tl', 'hff_tf', 'hff_bf', 'hff_bl')
    if name == 'hexa_face_right':
        return _bilinear_quad_weights(pts, H_TF, H_TR, H_BR, H_BF, 'hfr_tf', 'hfr_tr', 'hfr_br', 'hfr_bf')

    # 3. Articulated 2-Bone Stilt Legs (all 8 legs)
    leg_map = {
        'tetra_leg_l':  TETRA_LEGS['t_l'],
        'tetra_leg_fl': TETRA_LEGS['t_fl'],
        'tetra_leg_br': TETRA_LEGS['t_br'],
        'tetra_leg_r':  TETRA_LEGS['t_r'],
        'hexa_leg_l':   HEXA_LEGS['h_l'],
        'hexa_leg_fr':  HEXA_LEGS['h_fr'],
        'hexa_leg_bl':  HEXA_LEGS['h_bl'],
        'hexa_leg_r':   HEXA_LEGS['h_r'],
    }
    if name in leg_map:
        b_up, b_lo, hip_px, knee_px, tip_px, _ = leg_map[name]
        return _leg_2bone_weights(pts, b_up, b_lo, hip_px, knee_px, tip_px)

    # 4. Rigid VFX & solid boulders/chips
    b = SKIN[name][0][0]
    return [[(b, 1.0)] for _ in range(len(pts))]


# =====================================================================
# ANALYTICAL HOST-LOCAL 2-BONE FLOOR-LOCK IK SOLVER (called in post())
# =====================================================================
def _to_spine(px):
    return np.array([px[0] - ORIGIN[0], ORIGIN[1] - px[1]], float)


def _wrap(deg: float) -> float:
    return (deg + 180.0) % 360.0 - 180.0


def _solve_2bone_leg(P, W, sk, b_up: str, b_lo: str, tip_setup_px, target_world: np.ndarray,
                     bend: float, weight: float = 1.0) -> None:
    if weight <= 1e-4:
        return
    host = sk.parent[b_up]
    Mh = W[host]
    cur_up = P.get(b_up, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    hip_local = np.array([sk.local[b_up][0] + cur_up[1], sk.local[b_up][1] + cur_up[2]], float)

    inv_Mh = np.linalg.inv(Mh)
    T_loc = (inv_Mh @ np.array([target_world[0], target_world[1], 1.0]))[:2]

    v1_0 = np.array(sk.local[b_lo], float)
    tip_sp = _to_spine(tip_setup_px)
    knee_sp = np.array(sk.setup[b_lo], float)
    v2_0 = tip_sp - knee_sp

    L1 = max(float(np.linalg.norm(v1_0)), 1.0)
    L2 = max(float(np.linalg.norm(v2_0)), 1.0)
    a1_0 = math.atan2(v1_0[1], v1_0[0])
    a2_0 = math.atan2(v2_0[1], v2_0[0])

    rel = T_loc - hip_local
    D = float(np.linalg.norm(rel))
    min_D = abs(L1 - L2) + 8.0
    max_D = (L1 + L2) * 0.996
    D_clamped = max(min_D, min(max_D, D))

    cos_a = max(-1.0, min(1.0, (L1 * L1 + D_clamped * D_clamped - L2 * L2) / (2.0 * L1 * D_clamped)))
    ang_base = math.atan2(rel[1], rel[0])
    th1 = ang_base + bend * math.acos(cos_a)
    K_loc = hip_local + L1 * np.array([math.cos(th1), math.sin(th1)])
    th2 = math.atan2(T_loc[1] - K_loc[1], T_loc[0] - K_loc[0])

    r1_ik = _wrap(math.degrees(th1 - a1_0))
    r2_ik = _wrap(math.degrees((th2 - a2_0) - (th1 - a1_0)))
    r2_ik = max(-58.0, min(58.0, r2_ik))

    r1_prev = cur_up[0]
    cur_lo = P.get(b_lo, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
    r2_prev = cur_lo[0]

    r1_out = r1_prev + _wrap(r1_ik - r1_prev) * weight
    r2_out = r2_prev + _wrap(r2_ik - r2_prev) * weight

    P[b_up] = (r1_out, cur_up[1], cur_up[2], cur_up[3], cur_up[4], cur_up[5], cur_up[6])
    P[b_lo] = (r2_out, cur_lo[1], cur_lo[2], cur_lo[3], cur_lo[4], cur_lo[5], cur_lo[6])


def post(P, W, f, sk):
    """Apply floor-locked 2-bone analytical IK for all active legs specified in f.extra['feet']."""
    feet = f.extra.get('feet')
    if not feet:
        return
    W_now = sk.world(P)
    for leg_key, spec in feet.items():
        if leg_key in TETRA_LEGS:
            b_up, b_lo, _, _, tip_px, bend = TETRA_LEGS[leg_key]
        elif leg_key in HEXA_LEGS:
            b_up, b_lo, _, _, tip_px, bend = HEXA_LEGS[leg_key]
        else:
            continue
        dx, dy, lock_w = spec
        rest_tip = _to_spine(tip_px)
        target = np.array([rest_tip[0] + dx, rest_tip[1] + dy], float)
        _solve_2bone_leg(P, W_now, sk, b_up, b_lo, tip_px, target, bend, lock_w)
