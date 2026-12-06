"""60Hz Mesh-Deformed Motion Validator & Software-Rendered PNG Contact Sheet Generator
for corsair_powderkeg_bot (火药桶工兵机 / Powderkeg Bot — facing LEFT).

Includes full per-triangle software warping for multi-bone weighted curved mesh (`fuse_rope`)!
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
import rigdef  # noqa: E402
from rigkit import S, all_attachment_names, load_rig, simulate  # noqa: E402

SRC_RAW = ROOT / 'source_assets/monsters/corsair_galleon/corsair_powderkeg_rgba.png'
PKG_DIR = ROOT / 'STS2_Things/animations/monsters/corsair_powderkeg_bot'
SPJSON = PKG_DIR / 'corsair_powderkeg_bot.spjson'
ATLAS_PNG = PKG_DIR / 'corsair_powderkeg_bot.png'
OUT_SHEET = HERE / 'out/contact_sheet.png'
OUT_DETAIL = HERE / 'out/detail_sheet.png'

REQUIRED_CLIPS = (
    'idle_loop', 'idle_lit', 'zipline_slide', 'zipline_land',
    'cast', 'attack', 'hurt', 'die', 'power_up', 'summon', 'revive',
)
REQUIRED_BONES = (
    'root', 'trolley_hook', 'trolley_wheel_plane', 'trolley_wheel',
    'cogwheel_plane', 'cogwheel', 'barrel_body', 'hoop_top', 'hoop_bot',
    'stave_bulge_l', 'stave_bulge_r', 'skid_front', 'skid_back',
    'fuse_0', 'fuse_1', 'fuse_2',
)
REQUIRED_EVENTS = {'cast': ['ignite'], 'attack': ['hit'], 'die': ['explode']}


def is_pot(n: int) -> bool:
    return n > 0 and (n & (n - 1)) == 0


def deform_mesh(rig: dict, sk, att_name: str, Wm: dict) -> np.ndarray:
    m = rig['mesh'][att_name]
    pts = np.empty((len(m['world']), 2), dtype=np.float32)
    for idx, (p, wl) in enumerate(zip(m['world'], m['wts'])):
        sx_all, sy_all = S((p[0], p[1]))
        wx = wy = 0.0
        for b, w in wl:
            bx, by = sk.setup[b]
            lx = sx_all - bx
            ly = sy_all - by
            M = Wm[b]
            wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
            wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
        pts[idx, 0] = wx
        pts[idx, 1] = wy
    return pts


def count_mesh_inversions(rig: dict, sk, att_name: str, Wm: dict, rest_signs: dict) -> int:
    pts = deform_mesh(rig, sk, att_name, Wm)
    tris = np.array(rig['mesh'][att_name]['tris'], dtype=np.int32).reshape(-1, 3)
    p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
    cross = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
    rs = rest_signs[att_name]
    valid = np.abs(rs) > 1e-4
    return int(np.sum(valid & ((cross * rs) < -1e-4)))


def render_pose(
    rig: dict, sk, parts_im: dict, frame: dict,
    W: int, H: int, ox: float, oy: float, scale: float,
    skip_slots: set[str] | None = None,
    return_rgba: bool = False,
    show_tracker: bool = False,
    draw_cable: bool = False,
) -> np.ndarray:
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    if not return_rgba:
        canvas[..., 0], canvas[..., 1], canvas[..., 2], canvas[..., 3] = 28.0, 34.0, 44.0, 255.0
        fy = int(round(oy))
        if fy < H:
            canvas[max(0, fy):, :, 0] = 44.0
            canvas[max(0, fy):, :, 1] = 38.0
            canvas[max(0, fy):, :, 2] = 34.0
            cv2.line(canvas, (0, fy), (W, fy), (132, 118, 96, 255), 1)

    Wm = sk.world(frame['pose'])
    if draw_cable and not return_rgba:
        Mt = Wm['trolley_hook']
        tx = int(round(ox + Mt[0, 2] * scale))
        ty = int(round(oy - Mt[1, 2] * scale)) - int(round(4.0 * scale))
        cv2.line(canvas, (0, ty + 28), (W, ty - 28), (168, 150, 114, 255), 2, cv2.LINE_AA)

    hidden = set(rigdef.HIDDEN_AT_REST)
    skip = skip_slots or set()

    for sl in rig['slots']:
        sname = sl['name']
        if sname in skip:
            continue
        att = frame['slot_att'].get(sname, sl.get('attachment'))
        if not att:
            continue
        default_a = 0.0 if sname in hidden else 1.0
        col = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
        if col[3] <= 0.004:
            continue

        m = rig['mesh'][att]
        im = parts_im[att]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, att, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)
        if dst_xy[:, 0].max() < 0 or dst_xy[:, 0].min() >= W or dst_xy[:, 1].max() < 0 or dst_xy[:, 1].min() >= H:
            continue

        imf = im.astype(np.float32)
        ia = imf[..., 3:4] / 255.0
        pm = np.dstack([imf[..., :3] * ia, imf[..., 3:4]])

        wts = m['wts']
        is_rigid = all(len(wl) == 1 and wl[0][0] == wts[0][0][0] for wl in wts)
        if is_rigid:
            bname = wts[0][0][0]
            bx, by = sk.setup[bname]
            Mb = Wm[bname]
            world_arr = np.array(m['world'], dtype=np.float64)
            u_min_idx = int(np.argmin(uvs[:, 0] + uvs[:, 1]))
            du = uvs[:, 0].max() - uvs[:, 0].min()
            dv = uvs[:, 1].max() - uvs[:, 1].min()
            mw = (world_arr[:, 0].max() - world_arr[:, 0].min()) / max(du, 1e-6)
            mh = (world_arr[:, 1].max() - world_arr[:, 1].min()) / max(dv, 1e-6)
            mx = world_arr[u_min_idx, 0] - uvs[u_min_idx, 0] * mw
            my = world_arr[u_min_idx, 1] - uvs[u_min_idx, 1] * mh

            c_src = np.float32([[0.0, 0.0], [pw, 0.0], [0.0, ph]])
            c_dst = []
            for u_c, v_c in ((0.0, 0.0), (1.0, 0.0), (0.0, 1.0)):
                sx_p, sy_p = S((mx + u_c * mw, my + v_c * mh))
                lx, ly = sx_p - bx, sy_p - by
                wx = Mb[0, 0] * lx + Mb[0, 1] * ly + Mb[0, 2]
                wy = Mb[1, 0] * lx + Mb[1, 1] * ly + Mb[1, 2]
                c_dst.append([ox + wx * scale, oy - wy * scale])
            M_aff = cv2.getAffineTransform(c_src, np.float32(c_dst))
            x0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
            y0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
            x1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
            y1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
            if x1 <= x0 or y1 <= y0:
                continue
            M_loc = M_aff.copy()
            M_loc[0, 2] -= x0
            M_loc[1, 2] -= y0
            warped_pm = cv2.warpAffine(
                pm, M_loc, (x1 - x0, y1 - y0),
                flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
            )
            wa = (warped_pm[..., 3:4] / 255.0) * col[3]
            wrgb_pm = warped_pm[..., :3] * np.array(col[:3], dtype=np.float32) * col[3]
            sub = canvas[y0:y1, x0:x1]
        else:
            # Deformed weighted curved mesh (fuse_rope!) rendered per-triangle in premultiplied RGBA
            bx0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
            by0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
            bx1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
            by1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
            if bx1 <= bx0 or by1 <= by0:
                continue
            layer = np.zeros((by1 - by0, bx1 - bx0, 4), dtype=np.float32)
            tris = m['tris']
            for k in range(0, len(tris), 3):
                i0, i1, i2 = tris[k], tris[k + 1], tris[k + 2]
                t_src = np.float32([src_xy[i0], src_xy[i1], src_xy[i2]])
                t_dst = np.float32([dst_xy[i0], dst_xy[i1], dst_xy[i2]])
                tx0 = max(bx0, int(np.floor(t_dst[:, 0].min())))
                ty0 = max(by0, int(np.floor(t_dst[:, 1].min())))
                tx1 = min(bx1, int(np.ceil(t_dst[:, 0].max())) + 1)
                ty1 = min(by1, int(np.ceil(t_dst[:, 1].max())) + 1)
                if tx1 <= tx0 or ty1 <= ty0:
                    continue
                sx0 = max(0, int(np.floor(t_src[:, 0].min())) - 1)
                sy0 = max(0, int(np.floor(t_src[:, 1].min())) - 1)
                sx1 = min(pw, int(np.ceil(t_src[:, 0].max())) + 1)
                sy1 = min(ph, int(np.ceil(t_src[:, 1].max())) + 1)
                if sx1 <= sx0 or sy1 <= sy0:
                    continue
                r_src = t_src - np.float32([sx0, sy0])
                r_dst = t_dst - np.float32([tx0, ty0])
                if abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                       (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0])) < 1e-4:
                    continue
                M_aff = cv2.getAffineTransform(r_src, r_dst)
                warped = cv2.warpAffine(
                    pm[sy0:sy1, sx0:sx1], M_aff, (tx1 - tx0, ty1 - ty0),
                    flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
                )
                mask = np.zeros((ty1 - ty0, tx1 - tx0), dtype=np.uint8)
                cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
                on = mask > 0
                lsub = layer[ty0 - by0:ty1 - by0, tx0 - bx0:tx1 - bx0]
                better = on & (warped[..., 3] > lsub[..., 3])
                lsub[better] = warped[better]
            wa = (layer[..., 3:4] / 255.0) * col[3]
            wrgb_pm = layer[..., :3] * np.array(col[:3], dtype=np.float32) * col[3]
            sub = canvas[by0:by1, bx0:bx1]

        if sl.get('blend') == 'additive':
            sub[..., :3] = np.clip(sub[..., :3] + wrgb_pm, 0.0, 255.0)
        elif return_rgba:
            dst_a = sub[..., 3:4] / 255.0
            out_a = wa + dst_a * (1.0 - wa)
            sub[..., :3] = (wrgb_pm + sub[..., :3] * dst_a * (1.0 - wa)) / np.maximum(out_a, 1e-6)
            sub[..., 3:4] = out_a * 255.0
        else:
            sub[..., :3] = sub[..., :3] * (1.0 - wa) + wrgb_pm

    if show_tracker and not return_rgba:
        Mt = Wm['trolley_hook']
        tx = int(round(ox + Mt[0, 2] * scale))
        ty = int(round(oy - Mt[1, 2] * scale))
        cv2.circle(canvas, (tx, ty), 5, (80, 255, 190, 255), 2)
        cv2.line(canvas, (tx - 9, ty), (tx + 9, ty), (80, 255, 190, 255), 1)
        cv2.line(canvas, (tx, ty - 9), (tx, ty + 9), (80, 255, 190, 255), 1)

    if return_rgba:
        return np.clip(canvas, 0, 255).astype(np.uint8)
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def main() -> None:
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_attachment_names()}

    # 1. Packaged files & POT atlas check (<= 1024x1024)
    for ext in ('.spjson', '.atlas', '.spatlas', '.png', '_skel_data.tres'):
        fp = PKG_DIR / f'corsair_powderkeg_bot{ext}'
        assert fp.exists() and fp.stat().st_size > 0, f'Missing packaged file: {fp}'
    aw, ah = rig['page']
    assert is_pot(aw) and is_pot(ah) and aw <= 1024 and ah <= 1024, f'Bad atlas POT size: {aw}x{ah}'
    with Image.open(ATLAS_PNG) as aim:
        assert aim.size == (aw, ah), f'Packaged PNG mismatch: {aim.size} vs {(aw, ah)}'

    sp = json.loads(SPJSON.read_text('utf-8'))
    assert sp['skeleton']['spine'] == '4.2.43', f'Wrong spine version: {sp["skeleton"]["spine"]}'
    bnames = {b['name'] for b in sp['bones']}
    for rb in REQUIRED_BONES:
        assert rb in bnames, f'Missing bone: {rb}'
    for rc in REQUIRED_CLIPS:
        assert rc in sp['animations'], f'Missing animation: {rc}'
    for cname, evs in REQUIRED_EVENTS.items():
        got = [e['name'] for e in sp['animations'][cname].get('events', [])]
        for ev in evs:
            assert ev in got, f'Missing event {ev} in {cname}: got={got}'

    # 2. Simulate all 11 clips at 60Hz
    sim = {cname: simulate(sk, anims, cname, dur, loop) for cname, (dur, loop) in anims.ANIMS.items()}
    W_rest = sk.world({})
    rest_signs = {}
    for att in rig['mesh']:
        pts = deform_mesh(rig, sk, att, W_rest)
        tris = np.array(rig['mesh'][att]['tris'], dtype=np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        rest_signs[att] = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])

    neg_scales = 0
    inversions = 0
    max_rigid_shear = 0.0
    max_rigid_sdev = 0.0
    for cname, frames in sim.items():
        for fr in frames:
            for b, val in fr['pose'].items():
                sx_v, sy_v = val[3], val[4]
                if sx_v <= 0.0 or sy_v <= 0.0:
                    neg_scales += 1
                if b in rigdef.RIGID_BONES:
                    max_rigid_shear = max(max_rigid_shear, abs(val[5]), abs(val[6]))
                    max_rigid_sdev = max(max_rigid_sdev, abs(sx_v - 1.0), abs(sy_v - 1.0))
            Wm = sk.world(fr['pose'])
            for sl in rig['slots']:
                att = fr['slot_att'].get(sl['name'], sl.get('attachment'))
                if att:
                    inversions += count_mesh_inversions(rig, sk, att, Wm, rest_signs)

    assert neg_scales == 0, f'neg_scales={neg_scales}'
    assert inversions == 0, f'inversions={inversions}'
    assert max_rigid_shear <= 1.5, f'max_rigid_shear={max_rigid_shear:.3f}deg > 1.5deg'
    assert max_rigid_sdev <= 1e-4, f'Unexpected uniform scale on rigid bone: {max_rigid_sdev:.5f}'
    assert (aw, ah) == (1024, 1024), f'Expected 1024x1024 POT atlas, got {aw}x{ah}'

    # Verify compact zipline_land vertical drop (<= 12.0 px!) & gentle zipline_slide swing (<= 7.0 deg!)
    max_land_drop = max(
        float(sk.world(fr['pose'])['barrel_body'][1, 2] - W_rest['barrel_body'][1, 2])
        for fr in sim['zipline_land']
    )
    assert max_land_drop <= 12.0, f'zipline_land vertical drop {max_land_drop:.2f}px > 12px!'
    max_slide_rot = max(
        abs(float(fr['pose'].get('hang_pivot', (0.0,))[0]))
        for fr in sim['zipline_slide']
    )
    assert max_slide_rot <= 7.0, f'zipline_slide hang_pivot rot {max_slide_rot:.2f}deg > 7deg!'

    # 3. Loop drift across ALL looping clips (`idle_loop`, `idle_lit`, `zipline_slide`)
    # NOTE: compares world matrices so continuous +360° wheel spins in `zipline_slide` match exact 0.0000!
    loop_drifts = {}
    max_loop_drift = 0.0
    max_loop_mat = 0.0
    for cname, (_, loop) in anims.ANIMS.items():
        if not loop:
            continue
        w0 = sk.world(sim[cname][0]['pose'])
        we = sk.world(sim[cname][-1]['pose'])
        ld = max(float(math.hypot(w0[b][0, 2] - we[b][0, 2], w0[b][1, 2] - we[b][1, 2])) for b in w0)
        lm = max(float(np.max(np.abs(w0[b] - we[b]))) for b in w0)
        loop_drifts[cname] = (ld, lm)
        max_loop_drift = max(max_loop_drift, ld)
        max_loop_mat = max(max_loop_mat, lm)
    assert max_loop_drift < 1e-4 and max_loop_mat < 1e-4, f'loop drift={loop_drifts}'

    # Verify zipline_slide continuous +360° spin in exported JSON (no backward snap!)
    zs_tw = sp['animations']['zipline_slide']['bones']['trolley_wheel']['rotate']
    zs_cg = sp['animations']['zipline_slide']['bones']['cogwheel']['rotate']
    assert abs(zs_tw[-1]['value'] - 360.0) < 0.1, f'trolley_wheel did not reach 360: {zs_tw[-1]}'
    assert abs(zs_cg[-1]['value'] - 360.0) < 0.1, f'cogwheel did not reach 360: {zs_cg[-1]}'

    # 4. Grounded skid floor drift in `idle_loop`, `idle_lit`, `cast`, `hurt` == 0.0000px!
    skid_drift = {}
    for cname in ('idle_loop', 'idle_lit', 'cast', 'hurt', 'power_up'):
        md = 0.0
        for fr in sim[cname]:
            Wm = sk.world(fr['pose'])
            for sb in rigdef.SKID_BONES:
                md = max(md, float(math.hypot(Wm[sb][0, 2] - W_rest[sb][0, 2], Wm[sb][1, 2] - W_rest[sb][1, 2])))
        skid_drift[cname] = md
        assert md < 1e-4, f'{cname} skid drift={md:.5f}px!'

    # 5. Rest-pose MAE against original source RGBA (rendered at 0.45x)
    raw = np.array(Image.open(SRC_RAW).convert('RGBA'))
    rh, rw = raw.shape[:2]
    ew, eh = int(round(rw * 0.45)), int(round(rh * 0.45))
    raw_s = cv2.resize(raw, (ew, eh), interpolation=cv2.INTER_AREA)
    rest_fr = {'t': 0.0, 'pose': {}, 'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {}}
    rest_rgba = render_pose(
        rig, sk, parts_im, rest_fr, ew, eh,
        rigdef.ORIGIN[0] * 0.45, rigdef.ORIGIN[1] * 0.45, 0.45 / rigdef.WORLD_SCALE,
        skip_slots={'ground_shadow'}, return_rgba=True,
    )
    pm_a = rest_rgba[..., :3].astype(np.float32) * (rest_rgba[..., 3:4].astype(np.float32) / 255.0)
    pm_b = raw_s[..., :3].astype(np.float32) * (raw_s[..., 3:4].astype(np.float32) / 255.0)
    rest_mae = float(np.mean(np.abs(pm_a - pm_b)))

    # 6. Verify die(end) strictly faded to alpha == 0.0000
    max_die_end_a = max(sim['die'][-1]['slot_rgba'].get(sl['name'], (1, 1, 1, 0))[3] for sl in rig['slots'])
    assert max_die_end_a <= 1e-4, f'die(end) not transparent: {max_die_end_a:.6f}'

    # 7. Exact Godot rest-pose tracker position (x, -y) of `trolley_hook`
    th_sx, th_sy = W_rest['trolley_hook'][0, 2], W_rest['trolley_hook'][1, 2]
    th_godot = (round(float(th_sx), 2), round(float(-th_sy), 2))
    sk_meta = sp['skeleton']

    # 8. Render main 20-tile (4x5) contact sheet PNG
    def sample(clip: str, t_s: float) -> dict:
        dur, _ = anims.ANIMS[clip]
        idx = min(len(sim[clip]) - 1, max(0, int(round((t_s / dur) * (len(sim[clip]) - 1)))))
        return sim[clip][idx]

    TW, TH = 310, 310
    sc = 0.98
    ox, oy = TW * 0.50, TH * 0.85

    def raw_tile() -> np.ndarray:
        tile = np.zeros((TH, TW, 3), dtype=np.float32)
        tile[..., 0], tile[..., 1], tile[..., 2] = 28.0, 34.0, 44.0
        fy = int(round(oy))
        tile[fy:, :] = (44.0, 38.0, 34.0)
        cv2.line(tile, (0, fy), (TW, fy), (132, 118, 96), 1)
        fsc = rigdef.WORLD_SCALE * sc
        rim = cv2.resize(raw, (int(round(rw * fsc)), int(round(rh * fsc))), interpolation=cv2.INTER_AREA)
        x0 = int(round(ox - rigdef.ORIGIN[0] * fsc))
        y0 = int(round(oy - rigdef.ORIGIN[1] * fsc))
        sx0, sy0 = max(0, -x0), max(0, -y0)
        dx0, dy0 = max(0, x0), max(0, y0)
        cw = min(rim.shape[1] - sx0, TW - dx0)
        ch = min(rim.shape[0] - sy0, TH - dy0)
        if cw > 0 and ch > 0:
            aa = rim[sy0:sy0 + ch, sx0:sx0 + cw, 3:4].astype(np.float32) / 255.0
            tile[dy0:dy0 + ch, dx0:dx0 + cw] = tile[dy0:dy0 + ch, dx0:dx0 + cw] * (1 - aa) + rim[sy0:sy0 + ch, sx0:sx0 + cw, :3] * aa
        return np.clip(tile, 0, 255).astype(np.uint8)

    tiles = [
        ('SOURCE RGBA (815x874)',           None,                           True,  False, False),
        ('REST + trolley_hook tracker',     rest_fr,                        False, True,  False),
        ('idle_loop @ 0.18s (+15d tick 1)', sample('idle_loop', 0.18),      False, False, False),
        ('idle_loop @ 1.08s (+45d tick 3)', sample('idle_loop', 1.08),      False, False, False),
        ('idle_lit @ 0.56s (white-hot)',    sample('idle_lit', 0.56),       False, False, False),
        ('idle_lit @ 0.72s (lid steam!)',   sample('idle_lit', 0.72),       False, False, False),
        ('idle_lit @ 0.96s (tense recoil)', sample('idle_lit', 0.96),       False, False, False),
        ('zipline_slide @ 0.16s (<=7deg)',  sample('zipline_slide', 0.16),  False, True,  True),
        ('zipline_slide @ 0.36s (sparks)',  sample('zipline_slide', 0.36),  False, True,  True),
        ('zipline_land @ 0.02s (<=12px)',   sample('zipline_land', 0.02),   False, False, False),
        ('zipline_land @ 0.16s (CRUNCH)',   sample('zipline_land', 0.16),   False, False, False),
        ('cast @ 0.24s (rock fwd)',         sample('cast', 0.24),           False, False, False),
        ('cast @ 0.44s (IGNITE+steam)',     sample('cast', 0.44),           False, False, False),
        ('hurt @ 0.06s (jolt+wisp)',        sample('hurt', 0.06),           False, False, False),
        ('attack @ 0.42s (vacuum cinch!)',  sample('attack', 0.42),         False, False, False),
        ('attack @ 0.48s (GOUACHE BLAST)',  sample('attack', 0.48),         False, False, False),
        ('attack @ 0.72s (cog+shards)',     sample('attack', 0.72),         False, False, False),
        ('die @ 0.16s (vacuum cinch!)',     sample('die', 0.16),            False, False, False),
        ('die @ 0.58s (cog+shards+skull)',  sample('die', 0.58),            False, False, False),
        ('die @ 1.12s (alpha=0.0000)',      sample('die', 1.12),            False, False, False),
    ]
    cols, rows = 4, 5
    sheet = Image.new('RGB', (cols * TW, 52 + rows * TH), (16, 18, 24))
    sd = ImageDraw.Draw(sheet)
    sd.text(
        (12, 10),
        f'corsair_powderkeg_bot V3 Spine {sp["skeleton"]["spine"]} | size={sk_meta["width"]:.1f}x{sk_meta["height"]:.1f}px | '
        f'atlas={aw}x{ah} | MAE={rest_mae:.2f} | trolley_hook(Godot)={th_godot}',
        fill=(248, 238, 212),
    )
    sd.text(
        (12, 29),
        f'bones={len(rig["bones"])} slots={len(rig["slots"])} | neg_sc={neg_scales} inv={inversions} | '
        f'loop={max_loop_drift:.4f}px | skid_drift={skid_drift["idle_loop"]:.4f}/{skid_drift["idle_lit"]:.4f}/{skid_drift["cast"]:.4f}/{skid_drift["hurt"]:.4f} | '
        f'sdev={max_rigid_sdev:.4f} | slide<={max_slide_rot:.1f}d | land_drop={max_land_drop:.1f}px | die_end_a={max_die_end_a:.4f}',
        fill=(140, 235, 185),
    )
    for idx, (lbl, fr, is_raw, trk, cab) in enumerate(tiles):
        ri, ci = divmod(idx, cols)
        t_oy = oy - (14 if cab else 0)
        t_sc = sc * (0.76 if ('BLAST' in lbl or 'cog+shards' in lbl) else 1.0)
        arr = raw_tile() if is_raw else render_pose(
            rig, sk, parts_im, fr, TW, TH, ox, t_oy, t_sc, show_tracker=trk, draw_cable=cab,
        )
        x0, y0 = ci * TW, 52 + ri * TH
        sheet.paste(Image.fromarray(arr, 'RGB'), (x0, y0))
        sd.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(72, 78, 92), width=1)
        sd.rectangle([x0 + 4, y0 + 4, x0 + min(TW - 4, len(lbl) * 6 + 20), y0 + 22], fill=(14, 16, 22))
        sd.text((x0 + 9, y0 + 8), lbl, fill=(252, 240, 208))
    sheet.save(OUT_SHEET, optimize=True)

    # 9. Render zoomed 3-row detail strip:
    #    Row 0 = Weighted Stave-Pressure Bulge vs Rigid Iron Hoops!
    #    Row 1 = 3-Bone Curved Fuse + Trolley Wheel (2.5D spin)
    #    Row 2 = Full 360deg 9-Tooth Bronze Cogwheel Ratchet Stepping!
    DW, DH = 240, 220
    dsheet = Image.new('RGB', (5 * DW, 32 + 3 * DH), (16, 18, 24))
    dd = ImageDraw.Draw(dsheet)
    dd.text((10, 9), 'V2 ZOOM DETAIL: Row1=Weighted Stave Bulge (Rigid Hoops!) | Row2=Fuse+Trolley 2.5D | Row3=9-Tooth Cogwheel Ratchet', fill=(252, 226, 148))
    bc_s = S((455.0, 440.0))
    tc_s = S((185.0, 92.0))
    cg_s = S((488.0, 775.0))
    for i in range(5):
        bulge_v = [0.0, 5.0, 10.0, 15.0, 20.0][i]
        fr_bulge = {
            't': 0.0,
            'pose': {
                'stave_bulge_l': (0.22 * bulge_v, -0.986 * bulge_v, -0.165 * bulge_v, 1.0, 1.0, 0.0, 0.0),
                'stave_bulge_r': (-0.22 * bulge_v, 0.986 * bulge_v * 1.04, 0.165 * bulge_v * 1.04, 1.0, 1.0, 0.0, 0.0),
            },
            'glow': {}, 'tint': (1, 1, 1, 1),
            'slot_rgba': {'crack_glow': (1.0, 0.92, 0.66, min(1.0, bulge_v / 16.0))},
            'slot_att': {},
        }
        bsc_m = 1.05
        a_mid = render_pose(rig, sk, parts_im, fr_bulge, DW, DH, DW * 0.50 - bc_s[0] * bsc_m, DH * 0.52 + bc_s[1] * bsc_m, bsc_m)
        dsheet.paste(Image.fromarray(a_mid, 'RGB'), (i * DW, 32))
        dd.rectangle([i * DW, 32, (i + 1) * DW - 1, 32 + DH - 1], outline=(82, 82, 92), width=1)
        dd.text((i * DW + 8, 38), f'stave_bulge=+{bulge_v:.0f}px', fill=(255, 240, 198))

        fr_up = {
            't': 0.0,
            'pose': {
                'trolley_wheel': (i * 72.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
                'fuse_0': (10.0 * math.sin(i * 1.4), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
                'fuse_1': (16.0 * math.sin(i * 1.4 - 0.9), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
                'fuse_2': (22.0 * math.sin(i * 1.4 - 1.8), 0.0, 0.0, 1.0, 1.0, 0.0, 0.0),
            },
            'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {},
        }
        tsc = 2.25
        a_top = render_pose(rig, sk, parts_im, fr_up, DW, DH, DW * 0.50 - tc_s[0] * tsc, DH * 0.56 + tc_s[1] * tsc, tsc, show_tracker=(i == 0))
        dsheet.paste(Image.fromarray(a_top, 'RGB'), (i * DW, 32 + DH))
        dd.rectangle([i * DW, 32 + DH, (i + 1) * DW - 1, 32 + 2 * DH - 1], outline=(82, 82, 92), width=1)
        dd.text((i * DW + 8, 38 + DH), f'wheel={i*72}d  fuse_p={i}', fill=(255, 240, 198))

        fr_bot = {
            't': 0.0,
            'pose': {'cogwheel': (i * 10.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)},
            'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {},
        }
        bsc = 2.40
        a_bot = render_pose(rig, sk, parts_im, fr_bot, DW, DH, DW * 0.50 - cg_s[0] * bsc, DH * 0.48 + cg_s[1] * bsc, bsc)
        dsheet.paste(Image.fromarray(a_bot, 'RGB'), (i * DW, 32 + 2 * DH))
        dd.rectangle([i * DW, 32 + 2 * DH, (i + 1) * DW - 1, 32 + 3 * DH - 1], outline=(82, 82, 92), width=1)
        dd.text((i * DW + 8, 38 + 2 * DH), f'cogwheel r=+{i*10}d (40d/tooth)', fill=(255, 240, 198))
    dsheet.save(OUT_DETAIL, optimize=True)

    print('=== VALIDATION PASS: corsair_powderkeg_bot V3 ===')
    print(f'  spine_version   : {sp["skeleton"]["spine"]}')
    print(f'  skeleton_size   : {sk_meta["width"]:.2f} x {sk_meta["height"]:.2f} px (x={sk_meta["x"]:.2f}, y={sk_meta["y"]:.2f})')
    print(f'  atlas_pot_size  : {aw} x {ah} px (RGBA8888, 5px pad + bleed)')
    print(f'  counts          : bones={len(sp["bones"])}, slots={len(sp["slots"])}, attachments={len(rig["mesh"])}, anims={len(sp["animations"])}')
    print(f'  neg_scales      : {neg_scales}')
    print(f'  inversions      : {inversions}')
    print(f'  loop_drift      : {max_loop_drift:.6f} px (mat={max_loop_mat:.6f}) -> { {k: round(v[0],6) for k,v in loop_drifts.items()} }')
    print(f'  skid_drift_idle : {skid_drift["idle_loop"]:.6f} px')
    print(f'  skid_drift_lit  : {skid_drift["idle_lit"]:.6f} px')
    print(f'  skid_drift_cast : {skid_drift["cast"]:.6f} px')
    print(f'  skid_drift_hurt : {skid_drift["hurt"]:.6f} px')
    print(f'  max_rigid_shear : {max_rigid_shear:.4f} deg (<= 1.5)')
    print(f'  max_rigid_sdev  : {max_rigid_sdev:.6f} (ZERO jelly scale!)')
    print(f'  max_slide_rot   : {max_slide_rot:.2f} deg (<= 7.0)')
    print(f'  max_land_drop   : {max_land_drop:.2f} px (<= 12.0)')
    print(f'  zipline_spins   : trolley_wheel={zs_tw[-1]["value"]:.1f}d, cogwheel={zs_cg[-1]["value"]:.1f}d')
    print(f'  die_end_alpha   : {max_die_end_a:.6f}')
    print(f'  rest_pose_mae   : {rest_mae:.3f}')
    print(f'  trolley_hook_sp : ({th_sx:.2f}, {th_sy:.2f})')
    print(f'  trolley_hook_gd : ({th_godot[0]:.2f}, {th_godot[1]:.2f})')
    print(f'  contact_sheet   : {OUT_SHEET}')
    print(f'  detail_sheet    : {OUT_DETAIL}')


if __name__ == '__main__':
    main()
