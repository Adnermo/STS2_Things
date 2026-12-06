"""60Hz Mesh-Deformed Motion Validator & Software Contact Sheet Renderer for corsair_bosun_bot."""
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
import rigdef  # noqa: E402
from rigkit import load_rig, simulate  # noqa: E402

KEY = 'corsair_bosun_bot'
SPJSON = ROOT / f'STS2_Things/animations/monsters/{KEY}/{KEY}.spjson'
ATLAS_PNG = ROOT / f'STS2_Things/animations/monsters/{KEY}/{KEY}.png'
SPATLAS = ROOT / f'STS2_Things/animations/monsters/{KEY}/{KEY}.spatlas'
TRES = ROOT / f'STS2_Things/animations/monsters/{KEY}/{KEY}_skel_data.tres'
OUT_SHEET = HERE / 'out/contact_sheet.png'
OUT_ZOOM = HERE / 'out/feature_zoom.png'

REQUIRED_CLIPS = [
    'idle_loop', 'zipline_slide', 'zipline_land',
    'cast', 'attack', 'hurt', 'die',
    'power_up', 'summon', 'revive',
]
REQUIRED_BONES = [
    'root', 'skids_base', 'stalk_leg', 'whistle_pipes', 'coat_torso',
    'bellows_0', 'bellows_1', 'bellows_2', 'horn_head', 'bosun_cap',
    'trolley_arm', 'trolley_wheel', 'trolley_hook', 'trolley_hook_tip',
    'ship_bell', 'bell_clapper', 'arm_upper', 'arm_fore', 'bell_mallet', 'ground_shadow',
]
REQUIRED_EVENTS = {
    'attack': [('hit', 0.42)],
    'cast': [('cast_hit', 0.48)],
}


def decode_spine_mesh_verts(sp_att: dict, bone_names: list[str]) -> list[list[tuple[str, float, float, float]]]:
    v = sp_att['vertices']
    i = 0
    out = []
    while i < len(v):
        cnt = int(v[i]); i += 1
        wl = []
        for _ in range(cnt):
            bi = int(v[i]); lx = float(v[i + 1]); ly = float(v[i + 2]); w = float(v[i + 3])
            i += 4
            wl.append((bone_names[bi], lx, ly, w))
        out.append(wl)
    return out


def deform_mesh_exact(decoded_verts: list, Wm: dict) -> np.ndarray:
    pts = np.empty((len(decoded_verts), 2), dtype=np.float32)
    for idx, wl in enumerate(decoded_verts):
        wx = wy = 0.0
        for bn, lx, ly, w in wl:
            M = Wm[bn]
            wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
            wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
        pts[idx, 0] = wx
        pts[idx, 1] = wy
    return pts


def count_inversions(pts: np.ndarray, tris: np.ndarray, rs: np.ndarray) -> int:
    p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
    cross = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
    valid = np.abs(rs) > 1e-4
    return int(np.sum(valid & ((cross * rs) < -1e-4)))


def render_pose(
    sp_data: dict,
    decoded_cache: dict,
    sk,
    parts_im: dict,
    frame: dict,
    W: int,
    H: int,
    ox: float,
    oy: float,
    scale: float,
    show_markers: bool = False,
) -> np.ndarray:
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 36.0; canvas[..., 1] = 44.0; canvas[..., 2] = 56.0; canvas[..., 3] = 255.0
    deck_y = int(round(oy - 14.0 * scale))
    canvas[max(0, deck_y):, :, 0] = 58.0
    canvas[max(0, deck_y):, :, 1] = 52.0
    canvas[max(0, deck_y):, :, 2] = 46.0
    cv2.line(canvas, (0, int(round(oy))), (W, int(round(oy))), (148, 134, 110, 255), 1)
    cv2.line(canvas, (int(round(ox)), max(0, int(round(oy - 8)))), (int(round(ox)), min(H - 1, int(round(oy + 8)))), (110, 210, 170, 255), 1)

    hidden = set(rigdef.HIDDEN_AT_REST)
    glow_of = set(rigdef.GLOW_OF)
    ga = float(getattr(rigdef, 'GLOW_ALPHA', 0.92))
    Wm = sk.world(frame['pose'])
    gt = frame['tint'] if len(frame['tint']) == 4 else tuple(frame['tint']) + (1.0,)
    atts_map = sp_data['skins'][0]['attachments']

    for sl in sp_data['slots']:
        sname = sl['name']
        att = frame['slot_att'].get(sname, sl.get('attachment'))
        if not att:
            continue
        if sname in glow_of:
            ov = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, 1.0))
            col = (ov[0], ov[1], ov[2], ga * frame['glow'].get(sname, 0.0) * gt[3] * ov[3])
        else:
            da = 0.0 if sname in hidden else 1.0
            ov = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, da))
            col = (gt[0] * ov[0], gt[1] * ov[1], gt[2] * ov[2], gt[3] * ov[3])
        if col[3] <= 0.004:
            continue

        sp_att = atts_map[sname][att]
        im = parts_im[att]
        ph, pw = im.shape[:2]
        uvs = np.array(sp_att['uvs'], dtype=np.float32).reshape(-1, 2)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dec = decoded_cache[(sname, att)]
        dst_world = deform_mesh_exact(dec, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)
        if dst_xy[:, 0].max() < 0 or dst_xy[:, 0].min() >= W or dst_xy[:, 1].max() < 0 or dst_xy[:, 1].min() >= H:
            continue

        is_rigid = all(len(wl) == 1 and wl[0][0] == dec[0][0][0] for wl in dec)
        layer = np.zeros((H, W, 4), dtype=np.float32)
        if is_rigid and len(src_xy) >= 3:
            i0 = 0
            i1 = int(np.argmax(np.sum((src_xy - src_xy[i0]) ** 2, axis=1)))
            v01 = src_xy[i1] - src_xy[i0]
            areas = np.abs(v01[0] * (src_xy[:, 1] - src_xy[i0, 1]) - v01[1] * (src_xy[:, 0] - src_xy[i0, 0]))
            i2 = int(np.argmax(areas))
            if areas[i2] > 1e-2:
                M_aff = cv2.getAffineTransform(
                    np.float32([src_xy[i0], src_xy[i1], src_xy[i2]]),
                    np.float32([dst_xy[i0], dst_xy[i1], dst_xy[i2]]),
                )
                x0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
                y0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
                x1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
                y1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
                if x1 > x0 and y1 > y0:
                    Ml = M_aff.copy(); Ml[0, 2] -= x0; Ml[1, 2] -= y0
                    im_f = im.astype(np.float32)
                    ia = im_f[..., 3:4] / 255.0
                    pm = np.concatenate([im_f[..., :3] * ia, im_f[..., 3:4]], axis=2)
                    wrp = cv2.warpAffine(pm, Ml, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
                    wa = wrp[..., 3:4]
                    wrp[..., :3] = np.where(wa > 0.25, wrp[..., :3] / np.maximum(wa / 255.0, 1e-4), 0.0)
                    layer[y0:y1, x0:x1] = wrp
        else:
            # Premultiplied triangle warp for smooth 3-bone weighted leather bellows!
            im_f = im.astype(np.float32)
            ia = im_f[..., 3:4] / 255.0
            pm_full = np.concatenate([im_f[..., :3] * ia, im_f[..., 3:4]], axis=2)
            tris = sp_att['triangles']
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
                if abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                       (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0])) < 1e-4:
                    continue
                patch = pm_full[sy0:sy1, sx0:sx1]
                M_aff = cv2.getAffineTransform(r_src, r_dst)
                wrp = cv2.warpAffine(patch, M_aff, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
                mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
                cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
                m_on = mask > 0
                sub = layer[y0:y1, x0:x1]
                # Straight-alpha unpack onto layer
                wa = wrp[..., 3:4]
                unp = np.zeros_like(wrp)
                unp[..., :3] = np.where(wa > 0.25, wrp[..., :3] / np.maximum(wa / 255.0, 1e-4), 0.0)
                unp[..., 3:4] = wa
                better = m_on & (unp[..., 3] > sub[..., 3])
                sub[better] = unp[better]

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    if show_markers:
        Mth = Wm['trolley_hook']
        tx = int(round(ox + float(Mth[0, 2]) * scale))
        ty = int(round(oy - float(Mth[1, 2]) * scale))
        cv2.line(canvas, (tx - 6, ty), (tx + 6, ty), (255, 60, 220, 255), 1)
        cv2.line(canvas, (tx, ty - 6), (tx, ty + 6), (255, 60, 220, 255), 1)
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _is_pot(n: int) -> bool:
    return n > 0 and (n & (n - 1)) == 0


def _bone_shear_deg(M: np.ndarray) -> float:
    vx = np.array([M[0, 0], M[1, 0]], dtype=float)
    vy = np.array([M[0, 1], M[1, 1]], dtype=float)
    nx, ny = np.linalg.norm(vx), np.linalg.norm(vy)
    if nx < 1e-9 or ny < 1e-9:
        return 90.0
    cos_ang = float(np.clip(np.dot(vx, vy) / (nx * ny), -1.0, 1.0))
    return abs(90.0 - math.degrees(math.acos(cos_ang)))


def main() -> None:
    rig, sk = load_rig()
    sp_data = json.loads(SPJSON.read_text('utf-8'))
    assert SPATLAS.exists() and TRES.exists() and ATLAS_PNG.exists(), 'Missing packaged files!'
    assert sp_data['skeleton']['spine'] == '4.2.43', f'Wrong spine version: {sp_data["skeleton"]["spine"]}'

    with Image.open(ATLAS_PNG) as aim:
        aw, ah = aim.size
    assert _is_pot(aw) and _is_pot(ah) and aw <= 1024 and ah <= 1024, f'Bad atlas size: {aw}x{ah}'
    assert rig['pad'] >= 4, f'Pad too small: {rig["pad"]}'

    bone_names = [b['name'] for b in sp_data['bones']]
    for rb in REQUIRED_BONES:
        assert rb in bone_names, f'Missing bone: {rb}'
    for rc in REQUIRED_CLIPS:
        assert rc in sp_data['animations'], f'Missing clip: {rc}'
    for cname, exp_evs in REQUIRED_EVENTS.items():
        got = [(e['name'], round(float(e['time']), 4)) for e in sp_data['animations'][cname].get('events', [])]
        assert got == exp_evs, f'{cname} events mismatch: got={got}, exp={exp_evs}'

    atts_map = sp_data['skins'][0]['attachments']
    decoded_cache, tris_cache, rest_signs = {}, {}, {}
    W_rest = sk.world({})
    for sname, smap in atts_map.items():
        for aname, satt in smap.items():
            dec = decode_spine_mesh_verts(satt, bone_names)
            tris = np.array(satt['triangles'], dtype=np.int32).reshape(-1, 3)
            decoded_cache[(sname, aname)] = dec
            tris_cache[(sname, aname)] = tris
            pts0 = deform_mesh_exact(dec, W_rest)
            p0, p1, p2 = pts0[tris[:, 0]], pts0[tris[:, 1]], pts0[tris[:, 2]]
            rest_signs[(sname, aname)] = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])

    # Confirm bellows_neck truly uses 3 weighted bones!
    bel_bones_used = {bn for wl in decoded_cache[('bellows_neck', 'bellows_neck')] for bn, _, _, w in wl if w > 0.01}
    assert bel_bones_used == {'bellows_0', 'bellows_1', 'bellows_2'}, f'bellows_neck bone set: {bel_bones_used}'

    # Load packed atlas slices directly from packaged .png via .atlas
    atlas_im = np.array(Image.open(ATLAS_PNG).convert('RGBA'))
    atlas_lines = (SPJSON.parent / f'{KEY}.atlas').read_text('utf-8').splitlines()
    parts_im = {}
    cur_reg = None; rx = ry = rw = rh = 0
    for ln in atlas_lines[5:]:
        if not ln.startswith('  ') and ln.strip():
            cur_reg = ln.strip()
        elif ln.strip().startswith('xy:'):
            rx, ry = [int(v.strip()) for v in ln.split(':', 1)[1].split(',')]
        elif ln.strip().startswith('size:'):
            rw, rh = [int(v.strip()) for v in ln.split(':', 1)[1].split(',')]
            parts_im[cur_reg] = atlas_im[ry:ry + rh, rx:rx + rw]

    sim = {cname: simulate(sk, anims, cname, dur, loop) for cname, (dur, loop) in anims.ANIMS.items()}

    neg_scales = 0
    inversions = 0
    max_plate_shear = 0.0
    max_plate_shear_where = ''
    min_scale_seen = 999.0

    for cname, frames in sim.items():
        for fr in frames:
            for bname, val in fr['pose'].items():
                sx, sy = val[3], val[4]
                min_scale_seen = min(min_scale_seen, sx, sy)
                if sx <= 0.0 or sy <= 0.0:
                    neg_scales += 1
            Wm = sk.world(fr['pose'])
            for pb in rigdef.RIGID_PLATE_BONES:
                sh = _bone_shear_deg(Wm[pb])
                if sh > max_plate_shear:
                    max_plate_shear = sh
                    max_plate_shear_where = f'{cname}.{pb}@{fr["t"]:.2f}s'
            for sl in sp_data['slots']:
                sn = sl['name']
                att = fr['slot_att'].get(sn, sl.get('attachment'))
                if not att:
                    continue
                pts = deform_mesh_exact(decoded_cache[(sn, att)], Wm)
                inversions += count_inversions(pts, tris_cache[(sn, att)], rest_signs[(sn, att)])

    assert neg_scales == 0, f'neg_scales={neg_scales}'
    assert inversions == 0, f'inversions={inversions}'
    assert max_plate_shear <= 3.0, f'max_plate_shear={max_plate_shear:.3f}deg at {max_plate_shear_where} > 3.0deg'

    max_loop_drift = 0.0
    for cname, (dur, loop) in anims.ANIMS.items():
        if not loop:
            continue
        w0 = sk.world(sim[cname][0]['pose'])
        we = sk.world(sim[cname][-1]['pose'])
        for b in w0:
            dp = float(math.hypot(w0[b][0, 2] - we[b][0, 2], w0[b][1, 2] - we[b][1, 2]))
            dm = float(np.max(np.abs(w0[b] - we[b])))
            max_loop_drift = max(max_loop_drift, dp, dm)
    assert max_loop_drift < 1e-4, f'max_loop_drift={max_loop_drift:.6f}'

    w_rot0 = sim['zipline_slide'][0]['pose']['trolley_wheel'][0]
    w_rote = sim['zipline_slide'][-1]['pose']['trolley_wheel'][0]
    assert abs((w_rote - w_rot0) - 360.0) < 1e-3, f'Pulley spin={w_rote - w_rot0:.2f}deg != 360'
    th_rest_xy = np.array(sk.setup['trolley_hook'], dtype=float)
    zipline_hook_drift = 0.0
    for fr in sim['zipline_slide']:
        Wm = sk.world(fr['pose'])
        zipline_hook_drift = max(zipline_hook_drift, float(np.linalg.norm(Wm['trolley_hook'][:2, 2] - th_rest_xy)))
    assert zipline_hook_drift < 1e-4, f'zipline_hook_drift={zipline_hook_drift:.6f}px'

    land_max_drop = max(fr['pose'].get('hang_pivot', (0, 0, 0, 1, 1, 0, 0))[2] for fr in sim['zipline_land'])
    assert land_max_drop <= 12.01, f'zipline_land max drop={land_max_drop:.2f}px > 12px'

    # Grounded ski-skids drift in idle_loop == 0.0000px & ZERO metronome ankle rocking!
    skid0 = deform_mesh_exact(decoded_cache[('skids_base', 'skids_base')], sk.world(sim['idle_loop'][0]['pose']))
    idle_skid_drift = 0.0
    idle_stalk_max_rot = 0.0
    for fr in sim['idle_loop']:
        sp = deform_mesh_exact(decoded_cache[('skids_base', 'skids_base')], sk.world(fr['pose']))
        idle_skid_drift = max(idle_skid_drift, float(np.max(np.linalg.norm(sp - skid0, axis=1))))
        idle_stalk_max_rot = max(idle_stalk_max_rot, abs(fr['pose'].get('stalk_leg', (0, 0, 0, 1, 1, 0, 0))[0]))
    assert idle_skid_drift < 1e-4, f'idle_skid_drift={idle_skid_drift:.6f}px'
    assert idle_stalk_max_rot <= 0.5, f'idle_loop metronome stalk_leg rot={idle_stalk_max_rot:.2f}deg > 0.5deg'

    # Zipline hang vertically poised (<= 7.5 deg gentle drag tilt!)
    zipline_max_tilt = max(abs(fr['pose'].get('hang_pivot', (0, 0, 0, 1, 1, 0, 0))[0]) for fr in sim['zipline_slide'])
    assert zipline_max_tilt <= 7.5, f'zipline_slide max tilt={zipline_max_tilt:.2f}deg > 7.5deg'

    # Measure attack @ 0.42s brass mallet striker center vs ship_bell left rim distance!
    sc = rigdef.SKEL_SCALE
    mal_head_loc = np.array([(114.0 - 168.0) * sc, (608.0 - 666.0) * sc, 1.0])
    bell_rim_loc = np.array([(222.0 - 248.0) * sc, (224.0 - 304.0) * sc, 1.0])
    Wa = sk.world(sim['attack'][int(round(0.42 * 60))]['pose'])
    mh_w = (Wa['bell_mallet'] @ mal_head_loc)[:2]
    br_w = (Wa['ship_bell'] @ bell_rim_loc)[:2]
    bell_hit_dist = float(np.linalg.norm(mh_w - br_w))
    assert bell_hit_dist <= 5.0, f'attack@0.42s mallet-to-bell dist={bell_hit_dist:.2f}px > 5.0px! mh={mh_w.round(1)} br={br_w.round(1)}'

    # V3 ANTI-GOOFY CAP LOCK: bosun_cap stays firmly seated across ALL clips (<= 5.0px rattle, NEVER detaching!)
    max_cap_hop = max(fr['pose'].get('bosun_cap', (0, 0, 0, 1, 1, 0, 0))[2] for fr in sim['cast'])
    max_cap_any_y = max(
        abs(fr['pose'].get('bosun_cap', (0, 0, 0, 1, 1, 0, 0))[2])
        for frames in sim.values() for fr in frames
    )
    max_cap_any_x = max(
        abs(fr['pose'].get('bosun_cap', (0, 0, 0, 1, 1, 0, 0))[1])
        for frames in sim.values() for fr in frames
    )
    assert 2.5 <= max_cap_hop <= 5.0, f'cast max_cap_rattle={max_cap_hop:.2f}px outside [2.5, 5.0]px'
    assert max_cap_any_y <= 5.0 and max_cap_any_x <= 3.0, f'bosun_cap detached! max_y={max_cap_any_y:.2f}px max_x={max_cap_any_x:.2f}px'

    # Verify die(end) glows strictly extinguished
    f_die_end = sim['die'][-1]
    die_glow_max = max(f_die_end['glow'].get('jewel_glow', 0.0), f_die_end['glow'].get('horn_glow', 0.0))
    assert die_glow_max <= 1e-4, f'die glow not extinguished: {die_glow_max}'

    # Rest-pose visible bounding box in Godot pixels (at scale=(1,1))
    exclude = set(rigdef.HIDDEN_AT_REST) | set(rigdef.GLOW_OF) | {'ground_shadow'}
    xs_all, ys_all = [], []
    for sl in sp_data['slots']:
        sn = sl['name']
        if sn in exclude:
            continue
        att = sl['attachment']
        pts = deform_mesh_exact(decoded_cache[(sn, att)], W_rest)
        xs_all.append(pts[:, 0]); ys_all.append(pts[:, 1])
    x_min, x_max = float(np.concatenate(xs_all).min()), float(np.concatenate(xs_all).max())
    y_min, y_max = float(np.concatenate(ys_all).min()), float(np.concatenate(ys_all).max())
    th_spine = (float(W_rest['trolley_hook'][0, 2]), float(W_rest['trolley_hook'][1, 2]))
    th_godot = (th_spine[0], -th_spine[1])

    def _sample(clip: str, t_s: float) -> dict:
        dur, _ = anims.ANIMS[clip]
        idx = min(len(sim[clip]) - 1, max(0, int(round((t_s / dur) * (len(sim[clip]) - 1)))))
        return sim[clip][idx]

    rest_fr = {'t': 0.0, 'pose': {}, 'glow': {'jewel_glow': 0.55, 'horn_glow': 0.05}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {}}
    tiles = [
        ('REST POSE (+trolley_hook)',      rest_fr,                            True),
        ('idle_loop @ 0.96s (bellows br)', _sample('idle_loop', 0.96),         False),
        ('idle_loop @ 1.72s (valve wisp)', _sample('idle_loop', 1.72),         False),
        ('zipline_slide @ 0.14s (<=7d)',   _sample('zipline_slide', 0.14),     True),
        ('zipline_slide @ 0.42s (poised)', _sample('zipline_slide', 0.42),     True),
        ('zipline_land @ 0.19s (ski brk)', _sample('zipline_land', 0.19),      False),
        ('cast @ 0.38s (+13d INHALE)',     _sample('cast', 0.38),              False),
        ('cast @ 0.49s (-12d BLAST!)',     _sample('cast', 0.49),              False),
        ('cast @ 0.62s (3WV + 4px cap)',   _sample('cast', 0.62),              False),
        ('cast @ 0.92s (bell pendul.)',    _sample('cast', 0.92),              False),
        ('attack @ 0.25s (wide coil)',     _sample('attack', 0.25),            False),
        ('attack @ 0.42s (BELL STRIKE!)',  _sample('attack', 0.42),            False),
        ('attack @ 0.52s (40d bell swg)',  _sample('attack', 0.52),            False),
        ('hurt @ 0.09s (3.6px cap rat)',   _sample('hurt', 0.09),              False),
        ('die @ 0.61s (SLAM + cap ON)',    _sample('die', 0.61),               False),
        ('die @ 1.14s (cold dark end)',    _sample('die', 1.14),               False),
    ]
    TW, TH = 400, 380
    cols, rows = 4, 4
    sheet = Image.new('RGB', (cols * TW, 52 + rows * TH), (18, 22, 28))
    sd = ImageDraw.Draw(sheet)
    sd.text((12, 8),
            f'{KEY} V3 | spine={sp_data["skeleton"]["spine"]} | atlas={aw}x{ah} (ts={rig["tex_scale"]:.2f}, {rig["tex_scale"]/sc:.2f}x) | '
            f'size={x_max-x_min:.1f}x{y_max-y_min:.1f}px | trolley_hook Godot=({th_godot[0]:.2f}, {th_godot[1]:.2f})',
            fill=(248, 238, 212))
    sd.text((12, 28),
            f'bones={len(bone_names)} slots={len(sp_data["slots"])} clips={len(sim)} | neg_sc={neg_scales} inv={inversions} '
            f'sh={max_plate_shear:.2f}d | loop={max_loop_drift:.4f}px | skid={idle_skid_drift:.4f}px zip={zipline_max_tilt:.1f}d cap={max_cap_hop:.1f}px drop={land_max_drop:.1f}px',
            fill=(146, 234, 186))
    for i, (lbl, fr, mk) in enumerate(tiles):
        ri, ci = divmod(i, cols)
        is_wide_wave = ('cast @ 0.49' in lbl or 'cast @ 0.62' in lbl or 'die @' in lbl)
        ox_t = TW * 0.74 if is_wide_wave else TW * 0.62
        oy_t = TH * 0.88 if 'zipline_slide' not in lbl else TH * 0.90
        rsc = 0.78 if is_wide_wave else 0.96
        arr = render_pose(sp_data, decoded_cache, sk, parts_im, fr, TW, TH, ox_t, oy_t, rsc, show_markers=mk)
        x0, y0 = ci * TW, 52 + ri * TH
        sheet.paste(Image.fromarray(arr, 'RGB'), (x0, y0))
        sd.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(74, 82, 96))
        sd.rectangle([x0 + 4, y0 + 4, x0 + min(TW - 5, 7 * len(lbl) + 14), y0 + 22], fill=(14, 18, 24))
        sd.text((x0 + 8, y0 + 7), lbl, fill=(250, 238, 206))
    sheet.save(OUT_SHEET)

    # Extra high-zoom 3-panel closeup: cast blast + brim-seated cap, attack bell strike contact, cast inhale compress
    zw, zh = 400, 400
    zm = Image.new('RGB', (zw * 3, zh + 26), (18, 22, 28))
    zd = ImageDraw.Draw(zm)
    for zi, (lbl, fr, zox, zoy, zsc, mk) in enumerate([
        ('ZOOM: cast @ 0.56s (cap 3.6px seated + waves)', _sample('cast', 0.56), 275, 550, 1.72, False),
        ('ZOOM: attack @ 0.42s (mallet -> ship_bell!)',   _sample('attack', 0.42), 285, 535, 1.85, False),
        ('ZOOM: cast @ 0.38s (+13d inhale + baton high)', _sample('cast', 0.38), 235, 535, 1.78, True),
    ]):
        arr = render_pose(sp_data, decoded_cache, sk, parts_im, fr, zw, zh, zox, zoy, zsc, show_markers=mk)
        zm.paste(Image.fromarray(arr, 'RGB'), (zi * zw, 26))
        zd.text((zi * zw + 8, 6), lbl, fill=(248, 238, 210))
    zm.save(OUT_ZOOM)

    print(f'=== VALIDATION PASSED: {KEY} V3 ===')
    print(f'  spine={sp_data["skeleton"]["spine"]}, atlas={aw}x{ah} POT, pad={rig["pad"]}px, tex_scale={rig["tex_scale"]:.2f} ({rig["tex_scale"]/sc:.2f}x supersamp)')
    print(f'  visible_bbox_spine: x=[{x_min:.2f}, {x_max:.2f}] (w={x_max-x_min:.2f}), y=[{y_min:.2f}, {y_max:.2f}] (h={y_max-y_min:.2f})')
    print(f'  bones={len(bone_names)}, slots={len(sp_data["slots"])}, clips={len(sim)}, bellows_bones={sorted(bel_bones_used)}')
    print(f'  neg_scales={neg_scales}, inversions={inversions}, min_scale={min_scale_seen:.4f}')
    print(f'  max_rigid_plate_shear={max_plate_shear:.3f}deg ({max_plate_shear_where})')
    print(f'  max_loop_drift={max_loop_drift:.6f}px, zipline_wheel_turn={w_rote - w_rot0:.2f}deg, zipline_hook_drift={zipline_hook_drift:.6f}px, zipline_max_tilt={zipline_max_tilt:.2f}deg')
    print(f'  zipline_land_max_drop={land_max_drop:.2f}px')
    print(f'  idle_skid_drift={idle_skid_drift:.6f}px, idle_stalk_max_rot={idle_stalk_max_rot:.3f}deg')
    print(f'  attack@0.42s mallet_head=({mh_w[0]:.1f},{mh_w[1]:.1f}) bell_rim=({br_w[0]:.1f},{br_w[1]:.1f}) dist={bell_hit_dist:.2f}px')
    print(f'  cast max_bosun_cap_rattle={max_cap_hop:.2f}px (all-clips max_y={max_cap_any_y:.2f}px, max_x={max_cap_any_x:.2f}px)')
    print(f'  die_end_glow_max={die_glow_max:.6f}')
    print(f'  trolley_hook rest: Spine=({th_spine[0]:.2f}, {th_spine[1]:.2f}) -> Godot=({th_godot[0]:.2f}, {th_godot[1]:.2f})')
    print(f'  contact_sheet={OUT_SHEET}')


if __name__ == '__main__':
    main()
