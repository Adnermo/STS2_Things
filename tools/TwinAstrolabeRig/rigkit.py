"""V3 Spine 4.2 Rig Builder & Deform / DrawOrder Exporter for ThingsTwinAstrolabe (双面星盘卫).

Supports:
  - Compact 2048x2048 atlas packing (full 1:1 painted parts + 0.5x soft additive VFX + periodic 360° ring ribbons).
  - Exact 16x12 polar lat-lon spherical meshes for `sun_planet_sphere`, `moon_planet_sphere`,
    `sun_fissure_glow`, and `moon_fissure_glow` (100% unweighted Spine 4.2 deform-ready!).
  - Exact 24x2 3D polar semicircle meshes for `sun_ring_3d_back/front` & `moon_ring_3d_back/front`,
    plus 4x12 curved twilight meridian ribbon `meridian_glow`.
  - Native Spine 4.2 `"attachments": {"default": {slot: {att: {"deform": [...]}}}}` vertex deform timelines!
  - Native Spine 4.2 `"drawOrder"` timelines (front/back ring swap at 90° halo + moonlet behind-planet occlusion!).
"""
from __future__ import annotations

import importlib
import importlib.util
import json
import math
import os
import pickle
import sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SHARED = HERE.parent / 'CaveMawRig'
sys.path.insert(0, str(SHARED))
sys.path.insert(0, str(HERE))

_spec = importlib.util.spec_from_file_location('_shared_rigkit', str(SHARED / 'rigkit.py'))
_rk = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(_rk)
from rigutil import Pose, clamp  # noqa: E402

R = _rk.R
NAME = _rk.NAME
GLOW_OF = _rk.GLOW_OF
CHAINS = _rk.CHAINS
FPS = _rk.FPS


# =============================================================================
# Parametric 3D Polar Mesh Builders (exact Spine-local coordinates, unweighted!)
# =============================================================================
def sphere_grid_xy(
    theta_deg: float,
    side: str,  # 'rest', 'sun', 'moon'
    R_px: float = R.SPHERE_R,
    n_lon: int = R.SPHERE_NLON,
    n_lat: int = R.SPHERE_NLAT,
    axis_deg: float = R.SPHERE_SPIN_AXIS_DEG,
) -> np.ndarray:
    """Return (N, 2) array of Spine-local (x, y) coordinates relative to `planet_sphere_b` (512, 494).
    Guarantees strictly monotonic x across every latitude row -> 0 triangle inversions for ALL theta in [0, 180]!
    """
    th = math.radians(max(0.0, min(180.0, theta_deg)))
    rad = math.radians(axis_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    # Latitude rows from -85.8 deg to +85.8 deg (r_lat >= 25.0px, sin=0.9973 -> round poles & 0 inversions!)
    lats = np.linspace(-math.radians(85.8), math.radians(85.8), n_lat + 1)
    s_vals = np.linspace(0.0, 1.0, n_lon + 1)
    half_pi = 0.5 * math.pi

    pts = np.zeros(((n_lat + 1) * (n_lon + 1), 2), dtype=np.float64)
    idx = 0
    for lat in lats:
        y_loc = R_px * math.sin(lat)  # Spine Y-up!
        r_lat = R_px * math.cos(lat)
        for s in s_vals:
            if side == 'rest':
                lon = -half_pi + math.pi * s
            elif side == 'sun':
                span = max(0.22, math.pi - th)
                lon = -half_pi + span * s
            else:  # 'moon'
                lon_m = half_pi - th
                span = max(0.22, th)
                lon = (half_pi - span) + span * s
                if th >= 0.22:
                    lon = lon_m + span * s
            # Strictly positive derivative even at ±90 deg limb (0.88 spherical sin + 0.12 linear) -> 0 collapsed tris!
            u_sph = 0.88 * math.sin(lon) + 0.12 * (lon / half_pi)
            x_loc = r_lat * u_sph
            sx = x_loc * ca - y_loc * sa
            sy = x_loc * sa + y_loc * ca
            pts[idx, 0] = sx
            pts[idx, 1] = sy
            idx += 1
    return pts


def sphere_grid_tris(n_lon: int = R.SPHERE_NLON, n_lat: int = R.SPHERE_NLAT) -> list[int]:
    """CCW triangles in Spine Y-up coordinates (strictly positive signed area)."""
    tris = []
    stride = n_lon + 1
    for j in range(n_lat):
        for i in range(n_lon):
            a = j * stride + i
            b = j * stride + (i + 1)
            c = (j + 1) * stride + (i + 1)
            d = (j + 1) * stride + i
            tris += [a, b, c, a, c, d]
    return tris


def meridian_ribbon_xy(
    theta_deg: float,
    half_width_rad: float = 0.24,
    R_px: float = R.SPHERE_R + 1.5,
    n_lat: int = R.SPHERE_NLAT,
    axis_deg: float = R.SPHERE_SPIN_AXIS_DEG,
) -> np.ndarray:
    """Curved 4x12 3D twilight horizon ribbon tracking exact planetary meridian lon_m = pi/2 - theta!"""
    th = math.radians(max(0.0, min(180.0, theta_deg)))
    half_pi = 0.5 * math.pi
    lon_c = max(-0.45 * math.pi, min(0.45 * math.pi, half_pi - th))
    hw = max(0.035, min(half_width_rad, 0.485 * math.pi - abs(lon_c)))
    rad = math.radians(axis_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    lats = np.linspace(-math.radians(85.5), math.radians(85.5), n_lat + 1)
    u_vals = np.linspace(-1.0, 1.0, 5)
    pts = np.zeros(((n_lat + 1) * 5, 2), dtype=np.float64)
    idx = 0
    for lat in lats:
        y_loc = R_px * math.sin(lat)
        r_lat = R_px * math.cos(lat)
        for u in u_vals:
            lon = lon_c + u * hw
            x_loc = r_lat * (0.88 * math.sin(lon) + 0.12 * (lon / half_pi))
            pts[idx, 0] = x_loc * ca - y_loc * sa
            pts[idx, 1] = x_loc * sa + y_loc * ca
            idx += 1
    return pts


def ring_3d_xy(
    pitch_deg: float,
    roll_deg: float,
    phi_spin_deg: float,
    is_front_mesh: bool,
    n_seg: int = R.RING_3D_NSEG,
    a_out: float = R.RING_3D_A,
    r_in: float = R.RING_3D_RIN,
    r_out: float = R.RING_3D_ROUT,
) -> np.ndarray:
    """Exact 3D projected polar semicircle mesh (25x2 = 50 verts) in Spine Y-up local coords around (512, 494)!

    Because `pitch_deg` stays strictly inside `[+20°, +160°]` (`sin(pitch) >= +0.34 > 0`),
    triangle orientation stays STRICTLY POSITIVE (`det > 0`) on EVERY frame with ZERO edge-on inversion!
      - `is_front_mesh=True`  covers rest `phi0 in [0, +pi]` (starts lower-right FRONT, spins +180° to upper-left BACK!)
      - `is_front_mesh=False` covers rest `phi0 in [-pi, 0]` (starts upper-left BACK, spins +180° to lower-right FRONT!)
    """
    pitch = math.radians(pitch_deg)
    roll = math.radians(roll_deg)  # Spine Y-up CCW (~+40 deg: lower-left -> upper-right)
    spin = math.radians(phi_spin_deg)
    sp = max(0.18, math.sin(pitch))  # strictly positive!

    # Major axis in Spine Y-up: u_vec = (cos(roll), sin(roll)) [points upper-right]
    # Minor front axis in Spine Y-up (lower-right!): v_vec = (sin(roll), -cos(roll))
    cr, sr = math.cos(roll), math.sin(roll)
    ux, uy = cr, sr
    vx, vy = sr, -cr

    phi0_start = 0.0 if is_front_mesh else -math.pi
    phi0_end = math.pi if is_front_mesh else 0.0
    phis = np.linspace(phi0_start, phi0_end, n_seg + 1) + spin
    radii = (a_out * r_in, a_out * r_out)

    # Row 0 = inner radius, Row 1 = outer radius -> stride = n_seg + 1
    pts = np.zeros((2 * (n_seg + 1), 2), dtype=np.float64)
    for row_i, rad_v in enumerate(radii):
        for k, phi in enumerate(phis):
            u_c = rad_v * math.cos(phi)
            v_c = rad_v * math.sin(phi) * sp
            pts[row_i * (n_seg + 1) + k, 0] = u_c * ux + v_c * vx
            pts[row_i * (n_seg + 1) + k, 1] = u_c * uy + v_c * vy
    return pts


def ring_3d_tris(n_seg: int = R.RING_3D_NSEG) -> list[int]:
    """CCW triangles for the 2-row polar semicircle ribbon in Spine Y-up coordinates!"""
    # Check orientation: as k increases (phi increases CCW in (u, v_screen_down) = CW in Spine Y-up!),
    # (u, v) has det([ux, vx; uy, vy]) = -1! So row0->row1 outward × increasing phi is CCW when ordered (a, d, c, a, c, b)!
    tris = []
    stride = n_seg + 1
    for k in range(n_seg):
        a = k                  # inner, k
        b = k + 1              # inner, k+1
        c = stride + (k + 1)   # outer, k+1
        d = stride + k         # outer, k
        tris += [a, b, c, a, c, d]
    return tris


def longest_increasing_subseq_indices(seq: list[int]) -> set[int]:
    n = len(seq)
    if n == 0:
        return set()
    dp = [1] * n
    prev = [-1] * n
    for i in range(n):
        for j in range(i):
            if seq[j] < seq[i] and dp[j] + 1 > dp[i]:
                dp[i] = dp[j] + 1
                prev[i] = j
    cur = max(range(n), key=lambda i: dp[i])
    chosen = set()
    while cur != -1:
        chosen.add(seq[cur])
        cur = prev[cur]
    return chosen


def compute_spine_draw_order_offsets(setup_slots: list[str], target_order: list[str]) -> list[dict] | None:
    """Exact Spine 4.2 DrawOrderTimeline `offsets` array sorted by original slot index ascending."""
    if target_order == setup_slots:
        return None
    s_idx = {s: i for i, s in enumerate(setup_slots)}
    t_idx = {s: i for i, s in enumerate(target_order)}
    seq = [s_idx[s] for s in target_order]
    unchanged = longest_increasing_subseq_indices(seq)
    offsets = []
    for orig_i, sname in enumerate(setup_slots):
        if orig_i not in unchanged:
            offsets.append({'slot': sname, 'offset': t_idx[sname] - orig_i})
    return offsets


# =============================================================================
# Atlas & Mesh Build
# =============================================================================
def build_astrolabe():
    """Pack full 1:1 painted parts + 0.5x soft additive VFX + periodic 360° ring ribbons into 2048x2048 atlas."""
    os.makedirs('out', exist_ok=True)
    meta = json.load(open('parts/meta.json'))
    bones = _rk.bone_list()
    bidx = {b['name']: i for i, b in enumerate(bones)}
    bpos = {b['name']: b['pos'] for b in bones}

    half_set = set(getattr(R, 'HALF_RES_ATLAS', ()))
    part_img_of = getattr(R, 'PART_IMAGE_OF', {})
    # Unique atlas regions to pack
    region_names = []
    for n in R.ORDER:
        reg = part_img_of.get(n, n)
        if reg not in region_names:
            region_names.append(reg)

    imgs = {}
    for reg in region_names:
        im = Image.open(f'parts/{reg}.png').convert('RGBA')
        if reg in half_set:
            im = im.resize((max(2, round(im.width * 0.5)), max(2, round(im.height * 0.5))), Image.LANCZOS)
        imgs[reg] = im

    PAD = 2

    def pack(PW, PH):
        rects = {}
        x = y = shelf = 0
        for reg in sorted(imgs, key=lambda k: -imgs[k].height):
            w, h = imgs[reg].width + 2 * PAD, imgs[reg].height + 2 * PAD
            if x + w > PW:
                x = 0
                y += shelf
                shelf = 0
            if y + h > PH:
                return None
            rects[reg] = (x + PAD, y + PAD)
            x += w
            shelf = max(shelf, h)
        return rects

    rects = None
    for PW, PH in [(1024, 1024), (2048, 1024), (2048, 1536), (2048, 2048), (4096, 2048)]:
        rects = pack(PW, PH)
        if rects:
            break
    assert rects is not None, 'Atlas overflow even at 4096x2048!'

    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for reg, (x, y) in rects.items():
        page.paste(imgs[reg], (x, y))
    P = np.array(page).astype(np.float32)
    known = P[..., 3] > 0
    col = P[..., :3].copy()
    for _ in range(6):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & ~known
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    P[..., :3] = col
    Image.fromarray(np.clip(P, 0, 255).astype(np.uint8)).save(f'out/{NAME}.png', optimize=True)

    atlas = [f'{NAME}.png', f'size: {PW},{PH}', 'format: RGBA8888', 'filter: Linear,Linear', 'repeat: none']
    for reg, (x, y) in rects.items():
        w, h = imgs[reg].size
        atlas += [reg, '  rotate: false', f'  xy: {x}, {y}', f'  size: {w}, {h}', f'  orig: {w}, {h}', '  offset: 0, 0', '  index: -1']
    open(f'out/{NAME}.atlas', 'w', newline='\n').write('\n'.join(atlas) + '\n')

    SPC = getattr(R, 'SPACING', {})
    sph_slots = set(getattr(R, 'SPHERICAL_DEFORM_SLOTS', ()))
    ring3d_slots = set(getattr(R, 'RING_3D_SLOTS', ()))

    def grid_mesh(n, spacing):
        al = np.array(Image.open(f'parts/{n}.png'))[..., 3]
        h, w = al.shape
        xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
        ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
        occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
        vid = {}
        verts = []
        tris = []

        def V(i, j):
            if (i, j) not in vid:
                vid[(i, j)] = len(verts)
                verts.append((xs[i], ys[j]))
            return vid[(i, j)]

        for j in range(len(ys) - 1):
            for i in range(len(xs) - 1):
                if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                    a, b, c, d = V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1)
                    tris += [a, b, c, a, c, d]
        verts = np.array(verts, float)
        uvs = np.stack([verts[:, 0] / w, verts[:, 1] / h], 1)
        return verts + np.array([meta[n]['x'], meta[n]['y']]), uvs, tris

    def spine_vertices_weighted(world, wts):
        out = []
        for p, wl in zip(world, wts):
            sp = _rk.S(p)
            out.append(len(wl))
            for b, w in wl:
                bp = _rk.S(bpos[b])
                out += [bidx[b], round(sp[0] - bp[0], 2), round(sp[1] - bp[1], 2), round(w, 4)]
        return out

    attachments = {}
    slots = []
    mesh = {}
    cx_s, cy_s = R.SPHERE_CENTER

    for n in R.ORDER:
        reg = part_img_of.get(n, n)
        bname = R.SKIN[n][0][0]
        if n in sph_slots:
            # Unweighted 16x12 polar spherical mesh in planet_sphere_b / fissure_glow_b local space!
            loc_pts = sphere_grid_xy(0.0, 'rest')
            tris = sphere_grid_tris()
            # Convert Spine-local (dx, dy) around (512, 494) -> source image pixel (px, py) -> UV on cropped part!
            m = meta[n]
            px = cx_s + loc_pts[:, 0]
            py = cy_s - loc_pts[:, 1]
            # Clamp UVs strictly inside [0.004, 0.996] of part texture
            u_arr = np.clip((px - m['x']) / max(m['w'], 1), 0.002, 0.998)
            v_arr = np.clip((py - m['y']) / max(m['h'], 1), 0.002, 0.998)
            uvs = np.stack([u_arr, v_arr], 1)
            world = np.stack([px, py], 1)
            flat_verts = [round(float(val), 2) for pair in loc_pts for val in pair]
            uv_flat = [round(float(v), 5) for v in uvs.flatten()]
            attachments[n] = {
                n: {
                    'type': 'mesh',
                    'path': reg,
                    'uvs': uv_flat,
                    'triangles': tris,
                    'vertices': flat_verts,
                    'hull': 0,
                    'width': m['w'],
                    'height': m['h'],
                }
            }
            mesh[n] = dict(world=world.tolist(), local=loc_pts.tolist(), uvs=uvs.tolist(), tris=tris, unweighted=True)
        elif n == 'meridian_glow':
            loc_pts = meridian_ribbon_xy(90.0)
            tris = sphere_grid_tris(n_lon=4, n_lat=R.SPHERE_NLAT)
            m = meta[n]
            u_vals = np.linspace(0.0, 1.0, 5)
            v_vals = np.linspace(1.0, 0.0, R.SPHERE_NLAT + 1)
            uvs = np.array([[u, v] for v in v_vals for u in u_vals], dtype=np.float64)
            world = np.stack([cx_s + loc_pts[:, 0], cy_s - loc_pts[:, 1]], 1)
            flat_verts = [round(float(val), 2) for pair in loc_pts for val in pair]
            attachments[n] = {
                n: {
                    'type': 'mesh',
                    'path': reg,
                    'uvs': [round(float(v), 5) for v in uvs.flatten()],
                    'triangles': tris,
                    'vertices': flat_verts,
                    'hull': 0,
                    'width': m['w'],
                    'height': m['h'],
                }
            }
            mesh[n] = dict(world=world.tolist(), local=loc_pts.tolist(), uvs=uvs.tolist(), tris=tris, unweighted=True)
        elif n in ring3d_slots:
            is_front = n.endswith('_front')
            loc_pts = ring_3d_xy(R.RING_3D_PITCH_REST, R.RING_3D_ROLL_REST, 0.0, is_front_mesh=is_front)
            tris = ring_3d_tris()
            m = meta[reg]
            # Periodic UV: front spans u in [0.0, 0.5], back spans u in [0.5, 1.0]; inner->outer spans v in [0.02, 0.98]
            u0, u1 = (0.0, 0.5) if is_front else (0.5, 1.0)
            us = np.linspace(u0, u1, R.RING_3D_NSEG + 1)
            vs = (0.02, 0.98)
            uvs = np.array([[u, v] for v in vs for u in us], dtype=np.float64)
            world = np.stack([cx_s + loc_pts[:, 0], cy_s - loc_pts[:, 1]], 1)
            flat_verts = [round(float(val), 2) for pair in loc_pts for val in pair]
            attachments[n] = {
                n: {
                    'type': 'mesh',
                    'path': reg,
                    'uvs': [round(float(v), 5) for v in uvs.flatten()],
                    'triangles': tris,
                    'vertices': flat_verts,
                    'hull': 0,
                    'width': m['w'],
                    'height': m['h'],
                }
            }
            mesh[n] = dict(world=world.tolist(), local=loc_pts.tolist(), uvs=uvs.tolist(), tris=tris, unweighted=True)
        else:
            world, uvs, tris = grid_mesh(n, SPC.get(n, 32))
            wts = R.weights(n, world)
            uv = [round(float(v), 5) for v in uvs.flatten()]
            attachments[n] = {
                n: {
                    'type': 'mesh',
                    'uvs': uv,
                    'triangles': tris,
                    'vertices': spine_vertices_weighted(world, wts),
                    'hull': 0,
                    'width': meta[n]['w'],
                    'height': meta[n]['h'],
                }
            }
            mesh[n] = dict(world=world.tolist(), uvs=uvs.tolist(), tris=tris, wts=wts, unweighted=False)

        slots.append({'name': n, 'bone': bname, 'attachment': n})

    json.dump(
        dict(bones=bones, slots=slots, attachments=attachments, page=[PW, PH], mesh=mesh),
        open('out/rig_static.json', 'w'),
    )
    print(
        f'ok {NAME}: atlas {PW}x{PH}, {len(bones)} bones, {len(slots)} slots, '
        f'{sum(len(m["world"]) for m in mesh.values())} verts, '
        f'{sum(len(m["tris"]) // 3 for m in mesh.values())} tris'
    )


# =============================================================================
# Simulation & Spine 4.2 Export (Bones + Slots RGBA + Deform + DrawOrder!)
# =============================================================================
def simulate_astrolabe(sk, A, name, dur, loop):
    n = int(math.ceil(dur * FPS - 1e-9))
    dt = 1.0 / FPS
    out = []
    post = getattr(R, 'post', None)
    for k in range(n + 1):
        t_out = min(k * dt, dur)
        tt = (t_out % dur) if loop and k < n else t_out
        if loop and k == n:
            tt = 0.0
        f = A.FUNCS[name](tt)
        P = Pose(f.P)
        if post:
            post(P, sk.world(P), f, sk)
        slot_rgba = {s: tuple(c) for s, c in f.extra.get('slot_rgba', {}).items()}
        deforms = f.extra.get('deform', {})
        draw_order = f.extra.get('draw_order', None)
        out.append({
            't': round(t_out, 5),
            'pose': dict(P),
            'glow': {g: clamp(f.glow.get(g, 0.0)) for g in GLOW_OF},
            'tint': tuple(f.tint),
            'slot_rgba': slot_rgba,
            'deform': deforms,
            'draw_order': draw_order,
        })
    if loop:
        out[-1] = dict(out[0], t=round(dur, 5))
    return out


def build_anim_astrolabe(sk, rig, frames):
    times = [f['t'] for f in frames]
    bones = {}
    for b in sk.idx:
        rot = [(f['pose'].get(b, (0, 0, 0, 1, 1))[0],) for f in frames]
        tr = [tuple(f['pose'].get(b, (0, 0, 0, 1, 1))[1:3]) for f in frames]
        sc = [tuple(f['pose'].get(b, (0, 0, 0, 1, 1))[3:5]) for f in frames]
        tl = {}
        if any(abs(v[0]) > 1e-3 for v in rot):
            ks = _rk.reduce_keys(times, rot, (0.04,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in tr):
            ks = _rk.reduce_keys(times, tr, (0.05, 0.05))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 2), 'y': round(tr[k][1], 2)} for k in ks]
        if any(abs(v[0] - 1) > 1e-4 or abs(v[1] - 1) > 1e-4 for v in sc):
            ks = _rk.reduce_keys(times, sc, (0.0005, 0.0005))
            tl['scale'] = [{'time': round(times[k], 4), 'x': round(sc[k][0], 4), 'y': round(sc[k][1], 4)} for k in ks]
        if tl:
            for arr in tl.values():
                if arr[0]['time'] == 0:
                    del arr[0]['time']
            bones[b] = tl

    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    slots = {}
    for s in rig['slots']:
        sname = s['name']
        default_a = 0.0 if sname in hidden_at_rest else 1.0
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
            vals.append((
                clamp(gt[0] * ov[0]),
                clamp(gt[1] * ov[1]),
                clamp(gt[2] * ov[2]),
                clamp(gt[3] * ov[3]),
            ))
        if sname != 'ground_shadow' or any(any(abs(c - 1.0) > 1e-3 for c in v) for v in vals):
            ks = _rk.reduce_keys(times, vals, (0.004,) * 4)
            slots[sname] = {'rgba': [{'time': round(times[k], 4), 'color': _rk.hexcol(*vals[k])} for k in ks]}
            if slots[sname]['rgba'][0]['time'] == 0:
                del slots[sname]['rgba'][0]['time']

    anim_out: dict = {'bones': bones, 'slots': slots}

    # --- Native Spine 4.2 Mesh Deform Timelines (`attachments.default.<slot>.<att>.deform`) ---
    deform_slots = sorted({sn for f in frames for sn in f.get('deform', {}).keys()})
    if deform_slots:
        att_tl: dict = {}
        for sname in deform_slots:
            base_loc = np.array(rig['mesh'][sname]['local'], dtype=np.float64)
            # Sample every 2nd frame (30Hz keys + linear Spine GPU interpolation = butter smooth 60fps & lean JSON!)
            n_f = len(frames)
            idxs = sorted(set(list(range(0, n_f, 2)) + [n_f - 1]))
            keys_out = []
            for ki in idxs:
                f = frames[ki]
                tgt = f.get('deform', {}).get(sname)
                entry: dict = {'time': round(times[ki], 4)}
                if tgt is not None:
                    diff = np.asarray(tgt, dtype=np.float64) - base_loc
                    if np.max(np.abs(diff)) > 0.05:
                        entry['vertices'] = [round(float(v), 3) for pair in diff for v in pair]
                keys_out.append(entry)
            # Strip trailing redundant identical empty keys while keeping exact boundary keys
            if keys_out and keys_out[0]['time'] == 0:
                del keys_out[0]['time']
            att_tl[sname] = {sname: {'deform': keys_out}}
        anim_out['attachments'] = {'default': att_tl}

    # --- Native Spine 4.2 DrawOrder Timeline ---
    setup_order = [s['name'] for s in rig['slots']]
    do_keys = []
    prev_order = None
    for f in frames:
        ord_cur = f.get('draw_order') or setup_order
        if ord_cur != prev_order:
            offsets = compute_spine_draw_order_offsets(setup_order, ord_cur)
            entry = {'time': round(f['t'], 4)}
            if offsets is not None:
                entry['offsets'] = offsets
            do_keys.append(entry)
            prev_order = list(ord_cur)
    if len(do_keys) > 1 or (len(do_keys) == 1 and 'offsets' in do_keys[0]):
        if do_keys[0]['time'] == 0:
            del do_keys[0]['time']
        anim_out['drawOrder'] = do_keys

    return anim_out


def export_astrolabe():
    rig, sk = _rk.load_rig()
    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    additive_slots = set(getattr(R, 'ADDITIVE_SLOTS', ()))
    for sl in rig['slots']:
        if sl['name'] in additive_slots:
            sl['blend'] = 'additive'
        if sl['name'] in hidden_at_rest:
            sl['color'] = 'ffffff00'

    A = importlib.import_module('anims')
    anim_json = {}
    allframes = {}
    for name, (dur, loop) in A.ANIMS.items():
        fr = simulate_astrolabe(sk, A, name, dur, loop)
        allframes[name] = fr
        anim_json[name] = build_anim_astrolabe(sk, rig, fr)

    bones = []
    for b in rig['bones']:
        e = {'name': b['name']}
        if b['parent']:
            e['parent'] = b['parent']
        lx, ly = sk.local[b['name']]
        if abs(lx) > 1e-6:
            e['x'] = round(lx, 2)
        if abs(ly) > 1e-6:
            e['y'] = round(ly, 2)
        bones.append(e)

    allw = np.array([
        _rk.S(p)
        for sname, m in rig['mesh'].items()
        if sname not in hidden_at_rest
        for p in m['world']
    ])
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)

    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '3',
            'spine': '4.2.0',
            'x': round(float(x0), 2),
            'y': round(float(y0), 2),
            'width': round(float(x1 - x0), 2),
            'height': round(float(y1 - y0), 2),
            'images': './',
            'audio': '',
        },
        'bones': bones,
        'slots': rig['slots'],
        'skins': [{'name': 'default', 'attachments': rig['attachments']}],
        'animations': anim_json,
    }
    json.dump(skel, open(f'out/{NAME}.json', 'w'), separators=(',', ':'))
    pickle.dump(allframes, open('out/frames.pkl', 'wb'))
    print(f'ok {NAME}: {len(allframes)} clips, bounds=({x0:.1f},{y0:.1f}) {x1-x0:.1f}x{y1-y0:.1f}')


if __name__ == '__main__':
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'build'
    if cmd == 'build':
        build_astrolabe()
    elif cmd == 'export':
        export_astrolabe()
    elif cmd == 'render':
        _rk.render_cli(sys.argv[2:])
    else:
        raise SystemExit(f'Unknown command: {cmd}')
