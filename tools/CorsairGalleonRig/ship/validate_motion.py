"""60 Hz Mesh-Deformed Motion Validator, Bezier Curve Verifier & Visual Audit Renderer
for corsair_galleon (铁帆海盗船 / Ironclad Corsair).
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(HERE))

import anims  # noqa: E402
import rigdef as R  # noqa: E402
from rigkit import RIG_SCALE, S, all_region_names, load_rig, simulate  # noqa: E402

PKG = ROOT / 'STS2_Things/animations/monsters/corsair_galleon'
SPJSON = PKG / 'corsair_galleon.spjson'
ATLAS_TXT = PKG / 'corsair_galleon.atlas'
SPATLAS = PKG / 'corsair_galleon.spatlas'
ATLAS_PNG = PKG / 'corsair_galleon.png'
TRES = PKG / 'corsair_galleon_skel_data.tres'
SRC_CLEAN = HERE / 'tmp/src_cleaned.png'
OUT = HERE / 'out'


def deform_mesh(rig: dict, sk, sname: str, Wm: dict) -> np.ndarray:
    m = rig['mesh'][sname]
    pts = np.empty((len(m['world']), 2), dtype=np.float32)
    ox0, oy0 = R.ORIGIN
    sc = RIG_SCALE
    for idx, (p, wl) in enumerate(zip(m['world'], m['wts'])):
        sxp = (p[0] - ox0) * sc
        syp = (oy0 - p[1]) * sc
        wx = wy = 0.0
        for b, w in wl:
            bx, by = sk.setup[b]
            lx = sxp - bx
            ly = syp - by
            M = Wm[b]
            wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
            wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
        pts[idx, 0] = wx
        pts[idx, 1] = wy
    return pts


def count_inversions(rig: dict, sk, sname: str, Wm: dict, rest_signs: dict) -> int:
    pts = deform_mesh(rig, sk, sname, Wm)
    tris = np.array(rig['mesh'][sname]['tris'], dtype=np.int32).reshape(-1, 3)
    p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
    cross = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
    rs = rest_signs[sname]
    valid = np.abs(rs) > 1e-4
    return int(np.sum(valid & ((cross * rs) < -1e-3)))


def make_coastal_bg(W: int, H: int, horizon_frac: float = 0.36, waterline_y: int | None = None) -> np.ndarray:
    """Clean coastal blue sea backdrop matching SparklingBlueSea theme."""
    bg = np.zeros((H, W, 3), dtype=np.uint8)
    hy = int(H * horizon_frac)
    for y in range(H):
        if y < hy:
            t = y / max(1, hy)
            bg[y, :, 0] = int(38 * (1 - t) + 128 * t)
            bg[y, :, 1] = int(68 * (1 - t) + 168 * t)
            bg[y, :, 2] = int(112 * (1 - t) + 206 * t)
        else:
            t = (y - hy) / max(1, H - hy)
            bg[y, :, 0] = int(72 * (1 - t) + 26 * t)
            bg[y, :, 1] = int(116 * (1 - t) + 56 * t)
            bg[y, :, 2] = int(156 * (1 - t) + 92 * t)
    # Subtle horizontal sea shimmer lines
    for i in range(hy + 10, H - 10, 14):
        x0 = ((i * 97) % (W - 60))
        ln = 24 + (i * 19) % 42
        bg[i:i + 1, x0:min(W, x0 + ln)] = np.clip(bg[i, x0].astype(int) + 28, 0, 255)
    if waterline_y is not None and 0 <= waterline_y < H:
        # Subtle darkened carriage railing line below waterline (optional indicator)
        cv2.line(bg, (0, waterline_y), (W, waterline_y), (165, 208, 218), 1)
    return bg


def render_pose(
    rig: dict,
    sk,
    parts_im: dict[str, np.ndarray],
    frame: dict,
    W: int,
    H: int,
    ox: float,
    oy: float,
    scale: float,
    bg_rgb: np.ndarray | None = None,
    skip_slots: set[str] | None = None,
    return_rgba: bool = False,
) -> np.ndarray:
    if bg_rgb is not None:
        canvas = np.zeros((H, W, 4), dtype=np.float32)
        canvas[..., :3] = bg_rgb.astype(np.float32)
        canvas[..., 3] = 255.0
    elif return_rgba:
        canvas = np.zeros((H, W, 4), dtype=np.float32)
    else:
        canvas = np.zeros((H, W, 4), dtype=np.float32)
        canvas[..., :3] = make_coastal_bg(W, H, horizon_frac=0.38, waterline_y=int(round(oy))).astype(np.float32)
        canvas[..., 3] = 255.0

    hidden = set(R.HIDDEN_AT_REST)
    skip = skip_slots or set()
    Wm = sk.world(frame['pose'])
    gt = frame.get('tint', (1.0, 1.0, 1.0, 1.0))

    for sl in rig['slots']:
        sname = sl['name']
        if sname in skip:
            continue
        default_a = 0.0 if sname in hidden else 1.0
        ov = frame.get('slot_rgba', {}).get(sname, (1.0, 1.0, 1.0, default_a))
        col = (gt[0] * ov[0], gt[1] * ov[1], gt[2] * ov[2], gt[3] * ov[3])
        if col[3] <= 0.004:
            continue

        m = rig['mesh'][sname]
        reg = m['region']
        im = parts_im[reg]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, sname, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)

        if dst_xy[:, 0].max() < 0 or dst_xy[:, 0].min() >= W or dst_xy[:, 1].max() < 0 or dst_xy[:, 1].min() >= H:
            continue

        wts = m['wts']
        is_rigid = all(len(wl) == 1 and wl[0][0] == wts[0][0][0] for wl in wts)
        layer = np.zeros((H, W, 4), dtype=np.float32)

        if is_rigid and len(src_xy) >= 3:
            bname = wts[0][0][0]
            bx, by = sk.setup[bname]
            ox0, oy0 = R.ORIGIN
            Mb = Wm[bname]
            meta_x = m['world'][0][0] - uvs[0, 0] * pw
            meta_y = m['world'][0][1] - uvs[0, 1] * ph
            c_src = np.float32([[0.0, 0.0], [pw, 0.0], [0.0, ph]])
            c_dst = []
            for sx_p, sy_p in c_src:
                lx = (meta_x + sx_p - ox0) * RIG_SCALE - bx
                ly = (oy0 - (meta_y + sy_p)) * RIG_SCALE - by
                wx = Mb[0, 0] * lx + Mb[0, 1] * ly + Mb[0, 2]
                wy = Mb[1, 0] * lx + Mb[1, 1] * ly + Mb[1, 2]
                c_dst.append([ox + wx * scale, oy - wy * scale])
            M_aff = cv2.getAffineTransform(c_src, np.float32(c_dst))
            x0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
            y0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
            x1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
            y1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
            if x1 > x0 and y1 > y0:
                M_loc = M_aff.copy()
                M_loc[0, 2] -= x0
                M_loc[1, 2] -= y0
                layer[y0:y1, x0:x1] = cv2.warpAffine(
                    im.astype(np.float32), M_loc, (x1 - x0, y1 - y0),
                    flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
                )
        else:
            tris = m['tris']
            for k in range(0, len(tris), 3):
                i0, i1, i2 = tris[k], tris[k + 1], tris[k + 2]
                t_src = np.float32([src_xy[i0], src_xy[i1], src_xy[i2]])
                t_dst = np.float32([dst_xy[i0], dst_xy[i1], dst_xy[i2]])
                x0 = max(0, int(np.floor(t_dst[:, 0].min())))
                y0 = max(0, int(np.floor(t_dst[:, 1].min())))
                x1 = min(W, int(np.ceil(t_dst[:, 0].max())) + 1)
                y1 = min(H, int(np.ceil(t_dst[:, 1].max())) + 1)
                if x1 <= x0 or y1 <= y0:
                    continue
                sx0 = max(0, int(np.floor(t_src[:, 0].min())))
                sy0 = max(0, int(np.floor(t_src[:, 1].min())))
                sx1 = min(pw, int(np.ceil(t_src[:, 0].max())) + 1)
                sy1 = min(ph, int(np.ceil(t_src[:, 1].max())) + 1)
                if sx1 <= sx0 or sy1 <= sy0:
                    continue
                r_src = t_src - np.float32([sx0, sy0])
                r_dst = t_dst - np.float32([x0, y0])
                area = abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                           (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0]))
                if area < 1e-4:
                    continue
                patch = im[sy0:sy1, sx0:sx1]
                M_aff = cv2.getAffineTransform(r_src, r_dst)
                warped = cv2.warpAffine(
                    patch, M_aff, (x1 - x0, y1 - y0),
                    flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE,
                )
                mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
                cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
                m_on = mask > 0
                sub = layer[y0:y1, x0:x1]
                # Prefer fuller alpha along shared triangle seams (zero dark hairline cracks!)
                wf = warped.astype(np.float32)
                take = m_on & (wf[..., 3] >= sub[..., 3])
                sub[take] = wf[take]

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        elif return_rgba:
            dst_a = canvas[..., 3:4] / 255.0
            out_a = a + dst_a * (1.0 - a)
            canvas[..., :3] = (rgb * a + canvas[..., :3] * dst_a * (1.0 - a)) / np.maximum(out_a, 1e-6)
            canvas[..., 3:4] = out_a * 255.0
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    if return_rgba:
        return np.clip(canvas, 0, 255).astype(np.uint8)
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _max_bone_pos_diff(w0: dict, w1: dict) -> float:
    return max(float(np.hypot(w0[b][0, 2] - w1[b][0, 2], w0[b][1, 2] - w1[b][1, 2])) for b in w0)


def _max_bone_mat_diff(w0: dict, w1: dict) -> float:
    return max(float(np.max(np.abs(w0[b] - w1[b]))) for b in w0)


def _max_rgba_diff(f0: dict, f1: dict, slots: list[dict], hidden: set[str]) -> float:
    mx = 0.0
    g0, g1 = f0.get('tint', (1, 1, 1, 1)), f1.get('tint', (1, 1, 1, 1))
    for sl in slots:
        sn = sl['name']
        da = 0.0 if sn in hidden else 1.0
        o0 = f0['slot_rgba'].get(sn, (1.0, 1.0, 1.0, da))
        o1 = f1['slot_rgba'].get(sn, (1.0, 1.0, 1.0, da))
        mx = max(mx, max(abs(g0[i] * o0[i] - g1[i] * o1[i]) for i in range(4)))
    return mx


def verify_bezier_and_meshes(sp: dict, atlas_regions: set[str]) -> tuple[int, int, float]:
    """Validate every exported weighted mesh and Spine 4.2 cubic Bezier curve in .spjson."""
    nb = len(sp['bones'])
    mesh_count = 0
    for sname, att_map in sp['skins'][0]['attachments'].items():
        for aname, att in att_map.items():
            assert att['type'] == 'mesh', f'{sname}/{aname} not mesh'
            reg = att.get('path', aname)
            assert reg in atlas_regions, f'{sname}/{aname} missing atlas region {reg}!'
            uvs = att['uvs']
            assert len(uvs) % 2 == 0
            nv = len(uvs) // 2
            tris = att['triangles']
            assert len(tris) % 3 == 0 and all(0 <= ti < nv for ti in tris)
            verts = att['vertices']
            p = 0
            vc = 0
            while p < len(verts):
                k = int(verts[p]); p += 1
                assert 1 <= k <= 4, f'{sname}: bad weight count {k}'
                ws = 0.0
                for _ in range(k):
                    bi = int(verts[p]); w = float(verts[p + 3]); p += 4
                    assert 0 <= bi < nb, f'{sname}: bad bone index {bi}'
                    assert w > 0.0, f'{sname}: non-positive weight {w}'
                    ws += w
                assert abs(ws - 1.0) <= 0.002, f'{sname}: weights sum={ws}'
                vc += 1
            assert vc == nv, f'{sname}: parsed {vc} verts != {nv}'
            mesh_count += 1

    curve_count = 0
    min_curve_scale = 999.0
    for cname, ad in sp['animations'].items():
        for bname, bd in ad.get('bones', {}).items():
            for ttype, arr in bd.items():
                exp_len = 4 if ttype == 'rotate' else 8
                for i, k in enumerate(arr):
                    t0 = float(k.get('time', 0.0))
                    if ttype == 'scale':
                        min_curve_scale = min(min_curve_scale, float(k.get('x', 1.0)), float(k.get('y', 1.0)))
                    if 'curve' in k:
                        assert i < len(arr) - 1, f'{cname}.{bname}.{ttype}: curve on final key!'
                        c = k['curve']
                        assert isinstance(c, list) and len(c) == exp_len, f'{cname}.{bname}.{ttype}: bad curve len {len(c)}'
                        t1 = float(arr[i + 1]['time'])
                        for axis in range(exp_len // 4):
                            cx1, cy1, cx2, cy2 = c[axis * 4:(axis + 1) * 4]
                            assert t0 - 1e-4 <= cx1 <= cx2 <= t1 + 1e-4, f'{cname}.{bname}.{ttype}: non-monotonic cx'
                            if ttype == 'scale':
                                y0 = float(k['x' if axis == 0 else 'y'])
                                y1 = float(arr[i + 1]['x' if axis == 0 else 'y'])
                                for s_i in range(1, 10):
                                    u = s_i / 10.0
                                    mu = 1.0 - u
                                    yv = mu**3 * y0 + 3 * mu**2 * u * cy1 + 3 * mu * u**2 * cy2 + u**3 * y1
                                    min_curve_scale = min(min_curve_scale, yv)
                        curve_count += 1
    assert min_curve_scale > 0.04, f'Exported Bezier scale dipped too low: {min_curve_scale}'
    return mesh_count, curve_count, min_curve_scale


def main() -> None:
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_region_names()}
    hidden = set(R.HIDDEN_AT_REST)

    # ── 1. Packaged files & atlas contract ───────────────────────────────────
    for fp in (SPJSON, ATLAS_TXT, SPATLAS, ATLAS_PNG, TRES):
        assert fp.exists() and fp.stat().st_size > 0, f'Missing packaged file: {fp}'
    aw, ah = rig['page']
    assert aw <= 2048 and ah <= 2048 and (aw & (aw - 1)) == 0 and (ah & (ah - 1)) == 0, f'Bad atlas POT size: {aw}x{ah}'
    with Image.open(ATLAS_PNG) as aim:
        assert aim.size == (aw, ah), f'Atlas PNG size mismatch: {aim.size} vs {(aw, ah)}'

    sp = json.loads(SPJSON.read_text('utf-8'))
    assert sp['skeleton']['spine'] == '4.2.43', f"Expected spine 4.2.43, got {sp['skeleton']['spine']}"
    spatlas = json.loads(SPATLAS.read_text('utf-8'))
    assert spatlas['source_path'] == 'res://STS2_Things/animations/monsters/corsair_galleon/corsair_galleon.atlas'
    assert spatlas['atlas_data'] == ATLAS_TXT.read_text('utf-8')
    tres_txt = TRES.read_text('utf-8')
    assert 'corsair_galleon.spatlas' in tres_txt and 'corsair_galleon.spjson' in tres_txt

    atlas_lines = ATLAS_TXT.read_text('utf-8').splitlines()
    atlas_regions = {ln.strip() for ln in atlas_lines[5:] if ln and not ln.startswith(' ')}

    # ── 2. Mandatory tracker bones, clips & events ───────────────────────────
    bone_map = {b['name']: b for b in sp['bones']}
    for tb in R.TRACKER_BONES:
        assert tb in bone_map, f'Missing tracker bone: {tb}'
    assert bone_map['pulley_aft']['parent'] == 'pulley_aft_rope_b'
    assert bone_map['pulley_fore']['parent'] == 'pulley_fore_rope_b'
    assert bone_map['cannon_muzzle_1']['parent'] == 'cannon_1_b'
    assert bone_map['cannon_muzzle_2']['parent'] == 'cannon_2_b'
    assert bone_map['cannon_muzzle_3']['parent'] == 'cannon_3_b'
    assert bone_map['funnel_top']['parent'] == 'funnel_lip'

    req_clips = {
        'idle_loop', 'attack', 'attack_rapid', 'summon', 'stun_enter', 'idle_reeling',
        'stun_recover', 'hurt', 'die', 'cast', 'power_up', 'revive',
    }
    assert set(sp['animations'].keys()) == req_clips, f"Clip mismatch: {set(sp['animations'].keys()) ^ req_clips}"
    for cname, exp_evs in anims.EVENTS.items():
        got = [(e['name'], round(float(e['time']), 4)) for e in sp['animations'][cname].get('events', [])]
        assert got == exp_evs, f'{cname} events mismatch: {got} vs {exp_evs}'

    mesh_cnt, curve_cnt, min_c_scale = verify_bezier_and_meshes(sp, atlas_regions)

    # ── 3. 60 Hz full simulation: scales, inversions, hull shear cap ─────────
    sim = {c: simulate(sk, anims, c, d, lp) for c, (d, lp) in anims.ANIMS.items()}
    W_rest = sk.world({})
    rest_signs = {}
    for sname in rig['mesh']:
        pts = deform_mesh(rig, sk, sname, W_rest)
        tris = np.array(rig['mesh'][sname]['tris'], dtype=np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        rest_signs[sname] = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])

    neg_scales = 0
    inversions = 0
    inv_where = []
    min_sx = min_sy = 999.0
    max_hull_sh = 0.0
    max_hull_sh_where = ''
    max_hull_sdev = 0.0
    idle_hull_sh = 0.0
    total_frames = 0

    for cname, frames in sim.items():
        for fr in frames:
            total_frames += 1
            for bname, val in fr['pose'].items():
                sx_v, sy_v = val[3], val[4]
                sh_v = max(abs(val[5]), abs(val[6]))
                min_sx = min(min_sx, sx_v)
                min_sy = min(min_sy, sy_v)
                if sx_v <= 0.0 or sy_v <= 0.0:
                    neg_scales += 1
                if bname in R.RIGID_HULL_BONES:
                    if sh_v > max_hull_sh:
                        max_hull_sh = sh_v
                        max_hull_sh_where = f'{cname}.{bname}@{fr["t"]:.2f}s'
                    max_hull_sdev = max(max_hull_sdev, abs(sx_v - 1.0), abs(sy_v - 1.0))
                    if cname == 'idle_loop':
                        idle_hull_sh = max(idle_hull_sh, sh_v)
            Wm = sk.world(fr['pose'])
            for sname in rig['mesh']:
                ci = count_inversions(rig, sk, sname, Wm, rest_signs)
                if ci > 0:
                    inversions += ci
                    if len(inv_where) < 8:
                        inv_where.append(f'{cname}.{sname}@{fr["t"]:.2f}s({ci})')

    assert neg_scales == 0, f'neg_scales={neg_scales}!'
    assert inversions == 0, f'inversions={inversions}: {inv_where}'
    assert max_hull_sh <= 3.0, f'Rigid hull max|shear|={max_hull_sh:.2f}deg at {max_hull_sh_where} (> 3.0deg)!'

    # ── 4. Exact loop closure & transition stance boundaries (0.0000px!) ─────
    max_loop_drift = 0.0
    max_alpha_err = 0.0
    for cname in ('idle_loop', 'idle_reeling'):
        f0, fe = sim[cname][0], sim[cname][-1]
        w0, we = sk.world(f0['pose']), sk.world(fe['pose'])
        max_loop_drift = max(max_loop_drift, _max_bone_pos_diff(w0, we), _max_bone_mat_diff(w0, we))
        max_alpha_err = max(max_alpha_err, _max_rgba_diff(f0, fe, rig['slots'], hidden))

    f_idle, w_idle = sim['idle_loop'][0], sk.world(sim['idle_loop'][0]['pose'])
    f_reel, w_reel = sim['idle_reeling'][0], sk.world(sim['idle_reeling'][0]['pose'])
    f_dead, w_dead = sim['die'][-1], sk.world(sim['die'][-1]['pose'])

    max_stance_err = 0.0
    boundary_pairs = [
        ('attack(0)==idle(0)',        sim['attack'][0],        f_idle, w_idle),
        ('attack(end)==idle(0)',      sim['attack'][-1],       f_idle, w_idle),
        ('attack_rapid(0)==idle(0)',  sim['attack_rapid'][0],  f_idle, w_idle),
        ('attack_rapid(end)==idle',   sim['attack_rapid'][-1], f_idle, w_idle),
        ('summon(0)==idle(0)',        sim['summon'][0],        f_idle, w_idle),
        ('summon(end)==idle(0)',      sim['summon'][-1],       f_idle, w_idle),
        ('stun_enter(0)==idle(0)',    sim['stun_enter'][0],    f_idle, w_idle),
        ('stun_enter(end)==reel(0)',  sim['stun_enter'][-1],   f_reel, w_reel),
        ('stun_recover(0)==reel(0)',  sim['stun_recover'][0],  f_reel, w_reel),
        ('stun_recover(end)==idle',   sim['stun_recover'][-1], f_idle, w_idle),
        ('hurt(0)==idle(0)',          sim['hurt'][0],          f_idle, w_idle),
        ('hurt(end)==idle(0)',        sim['hurt'][-1],         f_idle, w_idle),
        ('die(0)==idle(0)',           sim['die'][0],           f_idle, w_idle),
        ('cast(0)==idle(0)',          sim['cast'][0],          f_idle, w_idle),
        ('cast(end)==idle(0)',        sim['cast'][-1],         f_idle, w_idle),
        ('power_up(0)==idle(0)',      sim['power_up'][0],      f_idle, w_idle),
        ('power_up(end)==idle(0)',    sim['power_up'][-1],     f_idle, w_idle),
        ('revive(0)==die(end)',       sim['revive'][0],        f_dead, w_dead),
        ('revive(end)==idle(0)',      sim['revive'][-1],       f_idle, w_idle),
    ]
    for lbl, fa, fb, wb in boundary_pairs:
        wa = sk.world(fa['pose'])
        dp = _max_bone_pos_diff(wa, wb)
        dm = _max_bone_mat_diff(wa, wb)
        da = _max_rgba_diff(fa, fb, rig['slots'], hidden)
        max_stance_err = max(max_stance_err, dp, dm)
        max_alpha_err = max(max_alpha_err, da)
        assert dp < 1e-4 and dm < 1e-4 and da < 1e-4, f'{lbl}: dp={dp:.5f} dm={dm:.5f} da={da:.5f}'

    max_die_end_a = max(
        f_dead['slot_rgba'].get(sl['name'], (1, 1, 1, 0.0 if sl['name'] in hidden else 1.0))[3]
        for sl in rig['slots']
    )
    assert max_loop_drift < 1e-4, f'max_loop_drift={max_loop_drift:.6f}'
    assert max_die_end_a < 1e-4, f'die(end) not vanished! max_a={max_die_end_a:.5f}'

    # ── 5. Rest-pose software render MAE vs cleaned source ───────────────────
    raw_c = np.array(Image.open(SRC_CLEAN).convert('RGBA'))
    rest_fr = {'t': 0.0, 'pose': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}}
    rest_rgba = render_pose(
        rig, sk, parts_im, rest_fr,
        W=1234, H=723, ox=R.ORIGIN[0], oy=R.ORIGIN[1], scale=1.0 / RIG_SCALE,
        skip_slots={'water_keel_shadow', 'water_foam_crest_a', 'water_foam_crest_b', 'stern_window_glow'},
        return_rgba=True,
    )
    pm_r = rest_rgba[..., :3].astype(np.float32) * (rest_rgba[..., 3:4].astype(np.float32) / 255.0)
    pm_s = raw_c[..., :3].astype(np.float32) * (raw_c[..., 3:4].astype(np.float32) / 255.0)
    mae_all = float(np.abs(pm_r - pm_s).mean())
    mae_op = float(np.abs(pm_r - pm_s)[raw_c[..., 3] > 180].mean())
    assert mae_all <= 1.8 and mae_op <= 1.8, f'Rest MAE too high: all={mae_all:.3f}, op={mae_op:.3f}'

    # ── 6. Exact Godot rest-pose tracker coordinates & NCreatureVisuals coords ──
    # Note: In Spine, +Y is UP; in Godot 2D (SpineSprite scale=(1,1)), +Y is DOWN => (x_godot, y_godot) = (x_spine, -y_spine)!
    print('=' * 78)
    print(f'PASS ALL 60 Hz CONTRACTS — corsair_galleon (Spine {sp["skeleton"]["spine"]})')
    print(f'  Atlas: {aw}x{ah} PNG ({ATLAS_PNG.stat().st_size / 1024:.1f} KiB) | .spjson ({SPJSON.stat().st_size / 1024:.1f} KiB)')
    print(f'  Bones={len(sp["bones"])}, Slots={len(sp["slots"])}, Attachments={mesh_cnt}, Regions={len(atlas_regions)}')
    print(f'  Verts={sum(len(m["world"]) for m in rig["mesh"].values())}, Tris={sum(len(m["tris"]) // 3 for m in rig["mesh"].values())}')
    print(f'  Bezier curves={curve_cnt} (min_curve_scale={min_c_scale:.4f})')
    print(f'  Simulated frames @ 60Hz={total_frames} across {len(sim)} clips')
    print(f'  neg_scales={neg_scales}, inversions={inversions}, min_scale=({min_sx:.4f}, {min_sy:.4f})')
    print(f'  loop_drift={max_loop_drift:.4f}px, stance_err={max_stance_err:.4f}px, alpha_err={max_alpha_err:.4f}')
    print(f'  rigid_hull max|shear|={max_hull_sh:.3f}deg ({max_hull_sh_where}) | idle|shear|={idle_hull_sh:.3f}deg | max|s-1|={max_hull_sdev:.4f}')
    print(f'  die(end) max_alpha={max_die_end_a:.4f} | rest MAE_all={mae_all:.3f}, MAE_opaque={mae_op:.3f}')
    print('-' * 78)
    print('Rest-pose Tracker Bones -> Godot local coords (x, -y) at SpineSprite scale=(1, 1):')
    tracker_godot = {}
    for tb in R.TRACKER_BONES:
        M = W_rest[tb]
        sx_t, sy_t = float(M[0, 2]), float(M[1, 2])
        gx, gy = round(sx_t, 2), round(-sy_t, 2)
        tracker_godot[tb] = (gx, gy)
        print(f'  {tb:18s}: spine=({sx_t:+7.2f}, {sy_t:+7.2f})  ->  godot=({gx:+7.2f}, {gy:+7.2f})')

    skel_b = sp['skeleton']
    full_l = round(skel_b['x'], 1)
    full_r = round(skel_b['x'] + skel_b['width'], 1)
    full_t = round(-(skel_b['y'] + skel_b['height']), 1)
    full_b = round(-skel_b['y'], 1)
    # Tight gameplay target/HP-bar bounds over the armored hull + main sails (excluding thin protruding bowsprit tip)
    hull_pts = np.vstack([deform_mesh(rig, sk, s, W_rest) for s in ('hull_body', 'prow_crest', 'sail_main_anchor', 'sail_fore_blue', 'mast_aft')])
    hl = round(float(hull_pts[:, 0].min()), 1)
    hr = round(float(hull_pts[:, 0].max()), 1)
    ht = round(-float(hull_pts[:, 1].max()), 1)
    hb = round(-float(hull_pts[:, 1].min()), 1)
    print('-' * 78)
    print(f'Full visual bbox (Godot Y-down): left={full_l}, top={full_t}, right={full_r}, bottom={full_b}  (w={skel_b["width"]:.1f}, h={skel_b["height"]:.1f})')
    print(f'Core hull+sails bbox (Godot):    left={hl}, top={ht}, right={hr}, bottom={hb}  (w={hr-hl:.1f}, h={hb-ht:.1f})')
    print(f'Image-center offset vs ORIGIN:   dx={(617.0 - R.ORIGIN[0]) * RIG_SCALE:+.2f}px (source ORIGIN={R.ORIGIN}, RIG_SCALE={RIG_SCALE:.6f})')
    print('=' * 78)

    # ── 7. Render High-Quality Visual Audit Sheets ───────────────────────────
    def sample(clip: str, t_s: float) -> dict:
        dur, _ = anims.ANIMS[clip]
        idx = min(len(sim[clip]) - 1, max(0, int(round((t_s / dur) * (len(sim[clip]) - 1)))))
        return sim[clip][idx]

    def make_sheet(filename: str, title: str, items: list[tuple[str, dict]], cols: int = 4, tw: int = 460, th: int = 290, sc: float = 0.50, ox_f: float = 0.45, oy_f: float = 0.84):
        rows = math.ceil(len(items) / cols)
        sheet = Image.new('RGB', (cols * tw, 44 + rows * th), (16, 22, 32))
        d = ImageDraw.Draw(sheet)
        d.text((14, 13), title, fill=(248, 236, 206))
        bg_tile = make_coastal_bg(tw, th, horizon_frac=0.38, waterline_y=int(round(th * oy_f)))
        for i, (lbl, fr) in enumerate(items):
            r_i, c_i = divmod(i, cols)
            arr = render_pose(rig, sk, parts_im, fr, tw, th, tw * ox_f, th * oy_f, sc, bg_rgb=bg_tile)
            x0, y0 = c_i * tw, 44 + r_i * th
            sheet.paste(Image.fromarray(arr, 'RGB'), (x0, y0))
            d.rectangle([x0, y0, x0 + tw - 1, y0 + th - 1], outline=(76, 94, 118), width=1)
            bw = min(tw - 8, 7 * len(lbl) + 18)
            d.rectangle([x0 + 5, y0 + 5, x0 + bw, y0 + 24], fill=(12, 18, 28))
            d.text((x0 + 10, y0 + 9), lbl, fill=(252, 236, 188))
        sheet.save(OUT / filename, optimize=True)

    # Sheet 1: Rest + idle_loop (4 phases showing 90-deg elliptical swell!) + attack (run-out + 3 shots + lineless smoke!) + rapid + summon + power_up
    total_v = sum(len(m['world']) for m in rig['mesh'].values())
    make_sheet(
        'preview_contact_idle_combat.png',
        f'corsair_galleon V3 Spine 4.2.43 - Elliptical Swell & Weighty Combat | {aw}x{ah} atlas | {len(sp["bones"])} bones | {total_v} verts | loop={max_loop_drift:.4f}px | sh={max_hull_sh:.2f}d',
        [
            ('REST POSE (t=0, scale=1:1)',           rest_fr),
            ('idle_loop @ 0.32s (BOW LIFT +3.5d)',   sample('idle_loop', 0.32)),
            ('idle_loop @ 1.12s (HIGH CREST 90d)',   sample('idle_loop', 1.12)),
            ('idle_loop @ 1.92s (BOW DIP + MIST)',   sample('idle_loop', 1.92)),
            ('idle_loop @ 2.72s (HEAVY TROUGH)',     sample('idle_loop', 2.72)),
            ('attack @ 0.20s (BARRELS RUN OUT +5)',  sample('attack', 0.20)),
            ('attack @ 0.38s (C1 BLAST + RECOIL)',   sample('attack', 0.38)),
            ('attack @ 0.52s (C2 BLAST + C1 SMOKE)', sample('attack', 0.52)),
            ('attack @ 0.67s (C3 BLAST + BILLOW)',   sample('attack', 0.67)),
            ('attack_rapid @ 0.91s (VOLLEY 2 FURY)', sample('attack_rapid', 0.91)),
            ('summon @ 0.44s (WHISTLE + PULLEYS)',   sample('summon', 0.44)),
            ('power_up @ 0.46s (STEAM + BATTERY)',   sample('power_up', 0.46)),
        ],
        cols=4, sc=0.47,
    )

    # Sheet 2: Stun (+11.5d heel + opposing masts), Reeling (slack sails + dark cough), Recover, Hurt, Die (3-Stage Titanic Sink!)
    make_sheet(
        'preview_contact_states_die.png',
        f'corsair_galleon V3 Spine 4.2.43 - Stun, Reeling, Hurt & Titanic Submersion | neg_sc={neg_scales} inv={inversions} die_end_a={max_die_end_a:.4f}',
        [
            ('stun_enter @ 0.17s (+11.6d HEEL!)',    sample('stun_enter', 0.17)),
            ('stun_enter @ 0.44s (SLAM + SPRAY)',    sample('stun_enter', 0.44)),
            ('idle_reeling @ 0.38s (SLACK SAILS)',   sample('idle_reeling', 0.38)),
            ('idle_reeling @ 1.32s (WALLOW+COUGH)',  sample('idle_reeling', 1.32)),
            ('stun_recover @ 0.36s (RIGHTING ROLL)', sample('stun_recover', 0.36)),
            ('hurt @ 0.06s (SHUDDER, CLEAN FOAM)',   sample('hurt', 0.06)),
            ('die @ 0.30s (STG1: -36d/+30d BREAK)',  sample('die', 0.30)),
            ('die @ 0.62s (STG2: STERN PLUNGE)',     sample('die', 0.62)),
            ('die @ 0.90s (STG2: MIDSHIP FLOOD)',    sample('die', 0.90)),
            ('die @ 1.18s (STG2: BOW +27d SINK)',    sample('die', 1.18)),
            ('die @ 1.46s (STG3: PENNANT+STEAM)',    sample('die', 1.46)),
            ('die @ 1.85s (VANISHED 0.0000)',        sample('die', 1.85)),
        ],
        cols=4, oy_f=0.77, sc=0.43,
    )

    # Sheet 3: Zoomed Close-ups (Cannon gunport recoil + lineless smoke, Sails, Opposing stun + sparks, Titanic break!)
    cw, ch = 460, 320
    close = Image.new('RGB', (cw * 2, 42 + ch * 2), (16, 22, 32))
    cd = ImageDraw.Draw(close)
    cd.text((12, 12), 'V3 Zoomed Audits - -12px Gunport Recoil & Lineless Gunsmoke, Elliptical Swell Mist, Opposing Stun, -36d/+30d Break', fill=(248, 236, 206))
    zoom_specs = [
        ('ZOOM: attack @ 0.52s (C1 smoke+recoil, C2 BLAST)',  sample('attack', 0.52),        -15.0,  72.0, 1.38),
        ('ZOOM: idle_loop @ 1.92s (bow dip + smooth mist)',   sample('idle_loop', 1.92),      55.0, 210.0, 0.92),
        ('ZOOM: stun_enter @ 0.17s (opposing masts+sparks)',  sample('stun_enter', 0.17),    -30.0, 275.0, 1.08),
        ('ZOOM: die @ 0.32s (splinters + -36d/+30d break)',   sample('die', 0.32),            10.0, 220.0, 0.92),
    ]
    for i, (lbl, fr, fx_s, fy_s, zsc) in enumerate(zoom_specs):
        r_i, c_i = divmod(i, 2)
        zbg = make_coastal_bg(cw, ch, horizon_frac=0.45)
        ox_z = cw * 0.5 - fx_s * zsc
        oy_z = ch * 0.5 + fy_s * zsc
        arr = render_pose(rig, sk, parts_im, fr, cw, ch, ox_z, oy_z, zsc, bg_rgb=zbg)
        x0, y0 = c_i * cw, 42 + r_i * ch
        close.paste(Image.fromarray(arr, 'RGB'), (x0, y0))
        cd.rectangle([x0, y0, x0 + cw - 1, y0 + ch - 1], outline=(90, 110, 136), width=1)
        cd.rectangle([x0 + 5, y0 + 5, x0 + min(cw - 8, 7 * len(lbl) + 18), y0 + 24], fill=(12, 18, 28))
        cd.text((x0 + 10, y0 + 9), lbl, fill=(252, 236, 188))
    close.save(OUT / 'preview_closeups_recoil_sails.png', optimize=True)

    # Sheet 4: 1:1 Rest Pose with Tracker Crosshairs & Godot NCreatureVisuals Bounds!
    TW, TH = 960, 588
    ox_r, oy_r = 425.0, 502.0
    rbg = make_coastal_bg(TW, TH, horizon_frac=0.42, waterline_y=int(oy_r))
    rarr = render_pose(rig, sk, parts_im, rest_fr, TW, TH, ox_r, oy_r, 1.0, bg_rgb=rbg)
    rim = Image.fromarray(rarr, 'RGB')
    rd = ImageDraw.Draw(rim)
    # Full visual bounds (cyan dashed-look box)
    rd.rectangle([ox_r + full_l, oy_r + full_t, ox_r + full_r, oy_r + full_b], outline=(100, 230, 255), width=1)
    # Core gameplay bounds (amber box)
    rd.rectangle([ox_r + hl, oy_r + ht, ox_r + hr, oy_r + hb], outline=(255, 200, 90), width=2)
    # ORIGIN (0, 0) crosshair
    rd.line([(ox_r - 14, oy_r), (ox_r + 14, oy_r)], fill=(120, 255, 140), width=2)
    rd.line([(ox_r, oy_r - 14), (ox_r, oy_r + 14)], fill=(120, 255, 140), width=2)
    rd.text((ox_r + 8, oy_r + 6), 'ORIGIN (0,0) keel waterline', fill=(130, 255, 150))
    # All 6 mandatory tracker bones!
    t_colors = {
        'pulley_aft':      (255, 90, 90),
        'pulley_fore':     (255, 90, 90),
        'cannon_muzzle_1': (255, 220, 70),
        'cannon_muzzle_2': (255, 220, 70),
        'cannon_muzzle_3': (255, 220, 70),
        'funnel_top':      (120, 240, 255),
    }
    for tb, (gx, gy) in tracker_godot.items():
        px, py = ox_r + gx, oy_r + gy
        cc = t_colors[tb]
        rd.ellipse([px - 6, py - 6, px + 6, py + 6], outline=cc, width=2)
        rd.line([(px - 10, py), (px + 10, py)], fill=cc, width=1)
        rd.line([(px, py - 10), (px, py + 10)], fill=cc, width=1)
        ty = (py + 22 if tb == 'cannon_muzzle_2' else (py + 10 if 'cannon' in tb else py - 20))
        tx = px - 122 if tb == 'cannon_muzzle_1' else (px - 58 if tb in ('pulley_aft', 'cannon_muzzle_2') else px + 10)
        tag = f'{tb} ({gx:+.0f},{gy:+.0f})'
        rd.rectangle([tx - 2, ty - 2, tx + len(tag) * 6 + 4, ty + 11], fill=(10, 14, 22))
        rd.text((tx, ty), tag, fill=cc)
    # Recommended V2 NCreatureVisuals markers (scaled cleanly for 442px canvas / ~745x434 opaque!)
    center_pos = (-6.0, -164.0)
    intent_pos = (-6.0, -442.0)
    orb_pos = (-6.0, -220.0)
    talk_pos = (-174.0, -258.0)
    for nm, (mx, my), mc in [
        ('CenterPos', center_pos, (255, 160, 255)),
        ('IntentPos', intent_pos, (255, 130, 180)),
        ('OrbPos',    orb_pos,    (180, 210, 255)),
        ('TalkPos',   talk_pos,   (210, 255, 190)),
    ]:
        px, py = ox_r + mx, oy_r + my
        rd.rectangle([px - 4, py - 4, px + 4, py + 4], fill=mc)
        rd.text((px + 7, py - 6), f'{nm} ({mx:.0f},{my:.0f})', fill=mc)
    rd.rectangle([8, 8, 710, 28], fill=(10, 16, 26))
    rd.text((14, 12), f'corsair_galleon 1:1 Godot Coordinates (scale=1,1) | Full={skel_b["width"]:.1f}x{skel_b["height"]:.1f}px | MAE={mae_all:.2f} (op={mae_op:.2f})', fill=(248, 236, 206))
    rim.save(OUT / 'preview_trackers_rest.png', optimize=True)

    # ── 8. Export compact looping GIFs for visual motion verification ────────
    def export_gif(clip: str, fname: str, step: int = 3, gw: int = 560, gh: int = 350, sc: float = 0.58, oy_f: float = 0.80):
        gbg = make_coastal_bg(gw, gh, horizon_frac=0.38, waterline_y=int(round(gh * oy_f)))
        frames_g = []
        seq = sim[clip][:-1:step] if anims.ANIMS[clip][1] else sim[clip][::step]
        for fr in seq:
            arr = render_pose(rig, sk, parts_im, fr, gw, gh, gw * 0.44, gh * oy_f, sc, bg_rgb=gbg)
            im_g = Image.fromarray(arr, 'RGB')
            dg = ImageDraw.Draw(im_g)
            dg.rectangle([6, 6, 175, 22], fill=(12, 18, 28))
            dg.text((10, 8), f'{clip}  t={fr["t"]:.2f}s', fill=(252, 236, 188))
            frames_g.append(im_g.quantize(colors=160, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE))
        ms = int(round(1000.0 * step / 60.0))
        frames_g[0].save(OUT / fname, save_all=True, append_images=frames_g[1:], duration=ms, loop=0, optimize=True)

    export_gif('idle_loop', 'preview_idle_loop.gif', step=4)
    export_gif('attack',    'preview_attack.gif',    step=2)
    export_gif('die',       'preview_die.gif',       step=3, oy_f=0.72, sc=0.52)
    print(f'Saved contact sheets + 3 GIFs -> {OUT}')


if __name__ == '__main__':
    main()
