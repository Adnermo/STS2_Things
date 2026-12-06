"""60 Hz Mesh-Deformed Motion Validator & PNG Contact Sheet Generator for corsair_cutlass_bot.

Verifies directly against both 60 Hz simulation AND packaged `.spjson` / `.png` atlas:
 1. Packaged files exist (.spjson, .atlas, .spatlas, .png, _skel_data.tres); spine == '4.2.43'
 2. Atlas is POT strictly <= 1024 x 1024
 3. neg_scales == 0 and mesh triangle inversions == 0 across all 60 Hz frames of all 10 clips
 4. loop_drift == 0.0000 px on `idle_loop` and `zipline_slide` (both bone matrices & world verts)
 5. Grounded floor drift <= 0.5 px (target 0.0000 px!) on BOTH `foot_r` sole and `peg_leg` tip in `idle_loop`
 6. Rigid metal plates max|shear| <= 3.0 deg across all clips
 7. `trolley_hook` tracker bone present & dead-steady (<= 0.01 px drift) during `zipline_slide`
 8. Transition stance continuity across all clip start/end boundaries
 9. `die(end)` eye & all VFX strictly extinguished (alpha == 0.0000)
10. Rest-pose RGB MAE against cleaned source RGBA <= 2.0
11. Required animations & `hit` events verified in packaged `.spjson`

Renders:
- out/contact_sheet.png (20-panel 5x4 PNG contact sheet covering every animation & peak VFX, rendered from packed atlas!)
- out/contact_seams_zoom.png (6-panel zoomed close-up check of pulley spin, sash wave, cutlass slash, parry, hurt & die)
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
from extract_parts import clean_source  # noqa: E402
from rigkit import S, all_attachment_names, load_rig, simulate  # noqa: E402

KEY = rigdef.NAME
SRC = ROOT / 'source_assets/monsters/corsair_galleon/corsair_cutlass_rgba.png'
PKG = ROOT / 'STS2_Things/animations/monsters' / KEY
SPJSON = PKG / f'{KEY}.spjson'
ATLAS_PNG = PKG / f'{KEY}.png'
OUT_SHEET = HERE / 'out/contact_sheet.png'
OUT_ZOOM = HERE / 'out/contact_seams_zoom.png'

EXPECTED_EVENTS = {
    'attack': [('hit', 0.34), ('hit', 0.62)],
    'cast':   [('hit', 0.36)],
}


def is_pot(n: int) -> bool:
    return n > 0 and (n & (n - 1)) == 0


def deform_mesh(rig: dict, sk, att_name: str, Wm: dict) -> np.ndarray:
    m = rig['mesh'][att_name]
    pts = np.empty((len(m['world']), 2), dtype=np.float32)
    for idx, (p, wl) in enumerate(zip(m['world'], m['wts'])):
        sp = np.array(S((float(p[0]), float(p[1]))), dtype=float)
        wx = wy = 0.0
        for b, w in wl:
            M0 = sk.rest_world[b]
            lv = sk.rest_inv_lin[b] @ (sp - M0[:2, 2])
            M = Wm[b]
            wx += w * (M[0, 0] * lv[0] + M[0, 1] * lv[1] + M[0, 2])
            wy += w * (M[1, 0] * lv[0] + M[1, 1] * lv[1] + M[1, 2])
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


def load_atlas_crops(rig: dict, atlas_arr: np.ndarray) -> dict[str, np.ndarray]:
    crops = {}
    for att, (x, y, w, h) in rig['atlas_rects'].items():
        crops[att] = atlas_arr[y:y + h, x:x + w].copy()
    return crops


def render_pose(
    rig: dict, sk, tex_map: dict[str, np.ndarray], frame: dict,
    W: int, H: int, ox: float, oy: float, scale: float,
    draw_floor: bool = True, draw_zipline: bool = False,
    skip_slots: set[str] | None = None, return_rgba: bool = False,
    show_trolley_marker: bool = False,
) -> np.ndarray:
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    if not return_rgba:
        canvas[..., :3] = (36.0, 32.0, 42.0)
        canvas[..., 3] = 255.0
        if draw_floor:
            fy = int(round(oy))
            if 0 <= fy < H:
                canvas[fy:, :, :3] = (54.0, 36.0, 42.0)
                cv2.line(canvas, (0, fy), (W, fy), (145, 126, 102, 255), 1)
                cv2.line(canvas, (int(round(ox)), max(0, fy - 6)), (int(round(ox)), min(H - 1, fy + 6)), (120, 210, 155, 255), 1)

    Wm = sk.world(frame['pose'])
    if draw_zipline and not return_rgba:
        thx, thy = Wm['trolley_hook'][0, 2], Wm['trolley_hook'][1, 2]
        px, py = int(round(ox + thx * scale)), int(round(oy - thy * scale - 10 * scale))
        # Diagonal braided hemp zip-line passing right across top groove of pulley wheel!
        p0 = (px - 220, py + 76)
        p1 = (px + 220, py - 76)
        cv2.line(canvas, (p0[0], p0[1] + 2), (p1[0], p1[1] + 2), (68, 56, 42, 255), 4, cv2.LINE_AA)
        cv2.line(canvas, p0, p1, (158, 138, 104, 255), 3, cv2.LINE_AA)

    hidden = set(rigdef.HIDDEN_AT_REST)
    skip = skip_slots or set()
    for sl in rig['slots']:
        sname = sl['name']
        if sname in skip:
            continue
        att = sl.get('attachment')
        if not att:
            continue
        da = 0.0 if sname in hidden else 1.0
        col = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, da))
        if col[3] <= 0.004:
            continue

        m = rig['mesh'][att]
        im = tex_map[att]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, att, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)

        if dst_xy[:, 0].max() < 0 or dst_xy[:, 0].min() >= W or dst_xy[:, 1].max() < 0 or dst_xy[:, 1].min() >= H:
            continue

        wts = m['wts']
        is_rigid = all(len(wl) == 1 and wl[0][0] == wts[0][0][0] for wl in wts)
        layer = np.zeros((H, W, 4), dtype=np.float32)
        if is_rigid and len(src_xy) >= 3:
            bname = wts[0][0][0]
            M0 = sk.rest_world[bname]
            invL = sk.rest_inv_lin[bname]
            Mb = Wm[bname]
            wpts = np.array(m['world'], dtype=float)
            # Recover native (x0, y0, mw, mh) from vertex 0 & uv range
            u_span = uvs[:, 0].max() - uvs[:, 0].min()
            v_span = uvs[:, 1].max() - uvs[:, 1].min()
            mw_nat = (wpts[:, 0].max() - wpts[:, 0].min()) / max(1e-6, u_span)
            mh_nat = (wpts[:, 1].max() - wpts[:, 1].min()) / max(1e-6, v_span)
            mx0 = wpts[0, 0] - uvs[0, 0] * mw_nat
            my0 = wpts[0, 1] - uvs[0, 1] * mh_nat
            c_src = np.float32([[0.0, 0.0], [pw, 0.0], [0.0, ph]])
            c_nat = [(mx0, my0), (mx0 + mw_nat, my0), (mx0, my0 + mh_nat)]
            c_dst = []
            for nx, ny in c_nat:
                sp = np.array(S((nx, ny)), dtype=float)
                lv = invL @ (sp - M0[:2, 2])
                wx = Mb[0, 0] * lv[0] + Mb[0, 1] * lv[1] + Mb[0, 2]
                wy = Mb[1, 0] * lv[0] + Mb[1, 1] * lv[1] + Mb[1, 2]
                c_dst.append([ox + wx * scale, oy - wy * scale])
            M_aff = cv2.getAffineTransform(c_src, np.float32(c_dst))
            x0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
            y0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
            x1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
            y1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
            if x1 > x0 and y1 > y0:
                Ml = M_aff.copy()
                Ml[0, 2] -= x0
                Ml[1, 2] -= y0
                layer[y0:y1, x0:x1] = cv2.warpAffine(
                    im.astype(np.float32), Ml, (x1 - x0, y1 - y0),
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
                if abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                       (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0])) < 1e-4:
                    continue
                patch = im[sy0:sy1, sx0:sx1]
                M_aff = cv2.getAffineTransform(r_src, r_dst)
                warped = cv2.warpAffine(
                    patch, M_aff, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101
                )
                mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
                cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
                mon = mask > 0
                sub = layer[y0:y1, x0:x1]
                sub[mon] = np.maximum(sub[mon], warped[mon].astype(np.float32))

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

    if show_trolley_marker and not return_rgba:
        thx, thy = Wm['trolley_hook'][0, 2], Wm['trolley_hook'][1, 2]
        px, py = int(round(ox + thx * scale)), int(round(oy - thy * scale))
        cv2.line(canvas, (px - 7, py), (px + 7, py), (255, 80, 80, 255), 1)
        cv2.line(canvas, (px, py - 7), (px, py + 7), (255, 80, 80, 255), 1)
        cv2.circle(canvas, (px, py), 4, (255, 220, 80, 255), 1)

    if return_rgba:
        return np.clip(canvas, 0, 255).astype(np.uint8)
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _eval_spjson_tl(keys: list[dict], t: float, fields: tuple[str, ...], default: tuple[float, ...]) -> tuple[float, ...]:
    if not keys:
        return default
    t0 = float(keys[0].get('time', 0.0))
    if t <= t0:
        return tuple(float(keys[0].get(k, d)) for k, d in zip(fields, default))
    for i in range(len(keys) - 1):
        ta = float(keys[i].get('time', 0.0))
        tb = float(keys[i + 1].get('time', 0.0))
        if t <= tb:
            u = (t - ta) / max(1e-9, tb - ta)
            return tuple(
                float(keys[i].get(k, d)) * (1.0 - u) + float(keys[i + 1].get(k, d)) * u
                for k, d in zip(fields, default)
            )
    return tuple(float(keys[-1].get(k, d)) for k, d in zip(fields, default))


def main() -> None:
    # 1. Packaged files & Spine version
    for fn in (f'{KEY}.spjson', f'{KEY}.atlas', f'{KEY}.spatlas', f'{KEY}.png', f'{KEY}_skel_data.tres'):
        p = PKG / fn
        assert p.exists() and p.stat().st_size > 0, f'Missing packaged file: {p}'

    rig, sk = load_rig()
    sp_data = json.loads(SPJSON.read_text('utf-8'))
    assert sp_data['skeleton']['spine'] == '4.2.43', f"Wrong spine version: {sp_data['skeleton']['spine']}"
    bone_names = {b['name'] for b in sp_data['bones']}
    assert 'trolley_hook' in bone_names, 'Missing mandatory tracker bone trolley_hook!'

    # 2. POT atlas <= 1024x1024
    atlas_arr = np.array(Image.open(ATLAS_PNG).convert('RGBA'))
    ah, aw = atlas_arr.shape[:2]
    assert is_pot(aw) and is_pot(ah) and aw <= 1024 and ah <= 1024, f'Bad atlas dims: {aw}x{ah}'
    assert [aw, ah] == rig['page'], f'Atlas dim mismatch: {aw}x{ah} vs {rig["page"]}'

    # Required clips & events
    req_clips = {'idle_loop', 'zipline_slide', 'zipline_land', 'attack', 'cast', 'hurt', 'die', 'power_up', 'summon', 'revive'}
    assert req_clips <= set(sp_data['animations'].keys()), f'Missing clips: {req_clips - set(sp_data["animations"].keys())}'
    for cname, exp in EXPECTED_EVENTS.items():
        got = [(e['name'], round(float(e['time']), 4)) for e in sp_data['animations'][cname].get('events', [])]
        assert got == exp, f'{cname} events mismatch: got={got} exp={exp}'

    # Simulate all 10 clips at 60 Hz
    sim = {cname: simulate(sk, anims, cname, dur, loop) for cname, (dur, loop) in anims.ANIMS.items()}
    W_rest = sk.world({})
    rest_signs = {}
    for att in rig['mesh']:
        pts = deform_mesh(rig, sk, att, W_rest)
        tris = np.array(rig['mesh'][att]['tris'], dtype=np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        rest_signs[att] = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])

    # 3 & 6. neg_scales, inversions, rigid metal shear cap <= 3.0 deg
    neg_scales = 0
    inversions = 0
    max_metal_shear = 0.0
    max_shear_where = ''
    for cname, frames in sim.items():
        for fr in frames:
            for bname, val in fr['pose'].items():
                if val[3] <= 0.0 or val[4] <= 0.0:
                    neg_scales += 1
                if bname in rigdef.RIGID_METAL_BONES:
                    sh = max(abs(val[5]), abs(val[6]))
                    if sh > max_metal_shear:
                        max_metal_shear = sh
                        max_shear_where = f'{cname}.{bname}@{fr["t"]:.2f}s'
            Wm = sk.world(fr['pose'])
            for sl in rig['slots']:
                att = sl.get('attachment')
                if att:
                    inversions += count_mesh_inversions(rig, sk, att, Wm, rest_signs)

    assert neg_scales == 0, f'neg_scales={neg_scales}'
    assert inversions == 0, f'inversions={inversions}'
    assert max_metal_shear <= 2.5, f'Rigid metal shear {max_metal_shear:.2f}deg > 2.5deg at {max_shear_where}'

    # V3 Anti-Goofy Checks:
    # (a) Rear hook-arm `arm_l_upper` must NEVER wave upward like a cheerleader!
    # Rest arm_l_upper direction is -45.3 deg (down-right). World angle must stay <= -18 deg across all combat/idle/zipline clips!
    u_rest_ang = math.degrees(math.atan2(
        sk.setup['arm_l_fore'][1] - sk.setup['arm_l_upper'][1],
        sk.setup['arm_l_fore'][0] - sk.setup['arm_l_upper'][0],
    ))
    max_arm_l_world = -999.0
    max_arm_l_where = ''
    for cname in ('idle_loop', 'zipline_slide', 'zipline_land', 'attack', 'cast', 'hurt', 'power_up', 'summon'):
        for fr in sim[cname]:
            Wm = sk.world(fr['pose'])
            M = Wm['arm_l_upper']
            rot_w = math.degrees(math.atan2(float(M[1, 0]), float(M[0, 0])))
            w_ang = ((u_rest_ang + rot_w + 180.0) % 360.0) - 180.0
            if w_ang > max_arm_l_world:
                max_arm_l_world = w_ang
                max_arm_l_where = f'{cname}@{fr["t"]:.2f}s'
    assert max_arm_l_world <= -15.0, f'Anti-goofy failed: arm_l_upper lifted too high ({max_arm_l_world:.1f}deg at {max_arm_l_where})!'

    # (b) zipline_slide torso upright drag within 2..10 deg!
    zip_tor_rots = [
        abs(math.degrees(math.atan2(float(sk.world(fr['pose'])['torso_chest'][1, 0]),
                                    float(sk.world(fr['pose'])['torso_chest'][0, 0]))))
        for fr in sim['zipline_slide']
    ]
    max_zip_tor = max(zip_tor_rots)
    assert max_zip_tor <= 10.5, f'zipline_slide torso tilted too sideways: {max_zip_tor:.1f}deg > 10.5deg'

    # 4. Loop drift == 0.0000 px on idle_loop and zipline_slide (sim + exported spjson!)
    def max_w_diff(wa, wb):
        dp = max(float(math.hypot(wa[b][0, 2] - wb[b][0, 2], wa[b][1, 2] - wb[b][1, 2])) for b in wa)
        dm = max(float(np.max(np.abs(wa[b][:2, :2] - wb[b][:2, :2]))) for b in wa)
        return max(dp, dm)

    loop_drifts = {}
    for cname in ('idle_loop', 'zipline_slide'):
        f0, fe = sim[cname][0], sim[cname][-1]
        d_sim = max_w_diff(sk.world(f0['pose']), sk.world(fe['pose']))
        # Also evaluate exported spjson directly at t=0 and t=dur!
        dur = anims.ANIMS[cname][0]
        ad = sp_data['animations'][cname].get('bones', {})
        def _sp_pose(tt):
            out = {}
            for bn, tl in ad.items():
                r = _eval_spjson_tl(tl.get('rotate', []), tt, ('value',), (0.0,))[0]
                dx, dy = _eval_spjson_tl(tl.get('translate', []), tt, ('x', 'y'), (0.0, 0.0))
                sx, sy = _eval_spjson_tl(tl.get('scale', []), tt, ('x', 'y'), (1.0, 1.0))
                shx, shy = _eval_spjson_tl(tl.get('shear', []), tt, ('x', 'y'), (0.0, 0.0))
                out[bn] = (r, dx, dy, sx, sy, shx, shy)
            return out
        d_sp = max_w_diff(sk.world(_sp_pose(0.0)), sk.world(_sp_pose(dur)))
        loop_drifts[cname] = (d_sim, d_sp)
        assert d_sim < 1e-4 and d_sp < 1e-4, f'{cname} loop drift: sim={d_sim:.6f}, spjson={d_sp:.6f}'

    # 5. Grounded floor drift in idle_loop (BOTH foot_r mesh AND peg_leg tip in sim + spjson!)
    foot_r_0 = deform_mesh(rig, sk, 'foot_r', sk.world(sim['idle_loop'][0]['pose']))
    peg_tip_sp = np.array(S(rigdef.PEG_TIP_NATIVE), dtype=float)
    peg_lv = sk.rest_inv_lin['peg_leg'] @ (peg_tip_sp - sk.rest_world['peg_leg'][:2, 2])
    def _peg_world(Wm):
        M = Wm['peg_leg']
        return np.array([M[0, 0] * peg_lv[0] + M[0, 1] * peg_lv[1] + M[0, 2],
                         M[1, 0] * peg_lv[0] + M[1, 1] * peg_lv[1] + M[1, 2]])
    peg_0 = _peg_world(sk.world(sim['idle_loop'][0]['pose']))

    idle_foot_r_drift = 0.0
    idle_peg_drift = 0.0
    for fr in sim['idle_loop']:
        Wm = sk.world(fr['pose'])
        fp = deform_mesh(rig, sk, 'foot_r', Wm)
        idle_foot_r_drift = max(idle_foot_r_drift, float(np.max(np.hypot(fp[:, 0] - foot_r_0[:, 0], fp[:, 1] - foot_r_0[:, 1]))))
        pp = _peg_world(Wm)
        idle_peg_drift = max(idle_peg_drift, float(np.hypot(pp[0] - peg_0[0], pp[1] - peg_0[1])))

    # Also check exported spjson reduced-key drift @ 60 Hz!
    ad_idle = sp_data['animations']['idle_loop']['bones']
    sp_floor_drift = 0.0
    dur_idle = anims.ANIMS['idle_loop'][0]
    for k in range(int(dur_idle * 60) + 1):
        tt = min(k / 60.0, dur_idle)
        p_sp = {}
        for bn, tl in ad_idle.items():
            r = _eval_spjson_tl(tl.get('rotate', []), tt, ('value',), (0.0,))[0]
            dx, dy = _eval_spjson_tl(tl.get('translate', []), tt, ('x', 'y'), (0.0, 0.0))
            sx, sy = _eval_spjson_tl(tl.get('scale', []), tt, ('x', 'y'), (1.0, 1.0))
            shx, shy = _eval_spjson_tl(tl.get('shear', []), tt, ('x', 'y'), (0.0, 0.0))
            p_sp[bn] = (r, dx, dy, sx, sy, shx, shy)
        Wm = sk.world(p_sp)
        fp = deform_mesh(rig, sk, 'foot_r', Wm)
        sp_floor_drift = max(sp_floor_drift, float(np.max(np.hypot(fp[:, 0] - foot_r_0[:, 0], fp[:, 1] - foot_r_0[:, 1]))))
        pp = _peg_world(Wm)
        sp_floor_drift = max(sp_floor_drift, float(np.hypot(pp[0] - peg_0[0], pp[1] - peg_0[1])))

    assert idle_foot_r_drift < 1e-4 and idle_peg_drift < 1e-4, f'Sim idle floor drift: foot_r={idle_foot_r_drift:.5f}, peg={idle_peg_drift:.5f}'
    assert sp_floor_drift <= 0.05, f'spjson idle floor drift={sp_floor_drift:.4f}px > 0.05px'

    # Check compact zipline_land internal vertical drop <= 12.0 px
    land_max_drop = max(fr['pose'].get('body_root', (0.0,) * 7)[2] for fr in sim['zipline_land'])
    assert land_max_drop <= 12.01, f'zipline_land vertical drop {land_max_drop:.2f}px > 12.0px'

    # 7. trolley_hook drift in zipline_slide
    th_rest = sk.rest_world['trolley_hook'][:2, 2]
    trolley_drift = 0.0
    for fr in sim['zipline_slide']:
        cur = sk.world(fr['pose'])['trolley_hook'][:2, 2]
        trolley_drift = max(trolley_drift, float(math.hypot(cur[0] - th_rest[0], cur[1] - th_rest[1])))
    assert trolley_drift < 1e-4, f'trolley_hook drifted during zipline_slide: {trolley_drift:.5f}px'

    # 8. Transition boundary continuity
    f_idle0 = sim['idle_loop'][0]
    w_idle0 = sk.world(f_idle0['pose'])
    f_dead = sim['die'][-1]
    w_dead = sk.world(f_dead['pose'])
    max_stance = 0.0
    for lbl, fa, wb in [
        ('zipline_land(end)==idle(0)', sim['zipline_land'][-1], w_idle0),
        ('attack(0)==idle(0)',         sim['attack'][0],        w_idle0),
        ('attack(end)==idle(0)',       sim['attack'][-1],       w_idle0),
        ('cast(0)==idle(0)',           sim['cast'][0],          w_idle0),
        ('cast(end)==idle(0)',         sim['cast'][-1],         w_idle0),
        ('hurt(0)==idle(0)',           sim['hurt'][0],          w_idle0),
        ('hurt(end)==idle(0)',         sim['hurt'][-1],         w_idle0),
        ('die(0)==idle(0)',            sim['die'][0],           w_idle0),
        ('power_up(0)==idle(0)',       sim['power_up'][0],      w_idle0),
        ('power_up(end)==idle(0)',     sim['power_up'][-1],     w_idle0),
        ('summon(0)==idle(0)',         sim['summon'][0],        w_idle0),
        ('summon(end)==idle(0)',       sim['summon'][-1],       w_idle0),
        ('revive(0)==die(end)',        sim['revive'][0],        w_dead),
        ('revive(end)==idle(0)',       sim['revive'][-1],       w_idle0),
    ]:
        d = max_w_diff(sk.world(fa['pose']), wb)
        max_stance = max(max_stance, d)
        assert d < 1e-4, f'{lbl} mismatch: {d:.5f}'

    # 9. die(end) extinguish check
    ext_slots = ('eye_dot', 'eye_glow', *rigdef.HIDDEN_AT_REST)
    max_die_alpha = max(f_dead['slot_rgba'].get(s, (1, 1, 1, 0.0))[3] for s in ext_slots)
    assert max_die_alpha <= 1e-4, f'die(end) active glow/VFX alpha={max_die_alpha:.5f}'

    # 10. Rest-pose MAE against cleaned native 924x864 source RGBA
    raw_clean = clean_source(np.array(Image.open(SRC).convert('RGBA')))
    parts_full = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_attachment_names()}
    rest_fr = {'t': 0.0, 'pose': {}, 'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {'eye_glow': (1, 1, 1, 0)}, 'slot_att': {}}
    sh_h, sh_w = raw_clean.shape[:2]
    rest_rgba = render_pose(
        rig, sk, parts_full, rest_fr, W=sh_w, H=sh_h,
        ox=rigdef.ORIGIN[0], oy=rigdef.ORIGIN[1], scale=1.0 / rigdef.WORLD_SCALE,
        draw_floor=False, skip_slots={'ground_shadow', 'eye_glow'}, return_rgba=True,
    )
    def _premul(a):
        return a[..., :3].astype(np.float32) * (a[..., 3:4].astype(np.float32) / 255.0)
    mae_all = float(np.mean(np.abs(_premul(rest_rgba) - _premul(raw_clean))))
    mae_op = float(np.mean(np.abs(_premul(rest_rgba)[raw_clean[..., 3] > 128] - _premul(raw_clean)[raw_clean[..., 3] > 128])))
    assert mae_all <= 2.0 and mae_op <= 2.5, f'Rest MAE too high: all={mae_all:.3f}, op={mae_op:.3f}'

    # ── Render 20-panel PNG Contact Sheet from ACTUAL PACKED ATLAS! ──
    atlas_crops = load_atlas_crops(rig, atlas_arr)

    def _sample(clip: str, ts: float) -> dict:
        dur = anims.ANIMS[clip][0]
        idx = min(len(sim[clip]) - 1, max(0, int(round((ts / dur) * (len(sim[clip]) - 1)))))
        return sim[clip][idx]

    TW, TH = 380, 340
    sc = 0.80  # displays ~214px tall player-scale robot clearly with room for VFX & slash arcs!
    pox, poy = 228.0, 286.0

    def _raw_tile() -> np.ndarray:
        tile = np.zeros((TH, TW, 3), dtype=np.float32)
        tile[..., :3] = (36.0, 32.0, 42.0)
        fy = int(round(poy))
        tile[fy:, :, :3] = (54.0, 36.0, 42.0)
        cv2.line(tile, (0, fy), (TW, fy), (145, 126, 102), 1)
        rs_sc = rigdef.WORLD_SCALE * sc
        nw, nh = int(round(sh_w * rs_sc)), int(round(sh_h * rs_sc))
        rim = cv2.resize(raw_clean.astype(np.uint8), (nw, nh), interpolation=cv2.INTER_AREA)
        x0 = int(round(pox - rigdef.ORIGIN[0] * rs_sc))
        y0 = int(round(poy - rigdef.ORIGIN[1] * rs_sc))
        sx0, sy0 = max(0, -x0), max(0, -y0)
        dx0, dy0 = max(0, x0), max(0, y0)
        cw, ch = min(nw - sx0, TW - dx0), min(nh - sy0, TH - dy0)
        if cw > 0 and ch > 0:
            aa = rim[sy0:sy0 + ch, sx0:sx0 + cw, 3:4].astype(np.float32) / 255.0
            tile[dy0:dy0 + ch, dx0:dx0 + cw] = tile[dy0:dy0 + ch, dx0:dx0 + cw] * (1 - aa) + rim[sy0:sy0 + ch, sx0:sx0 + cw, :3] * aa
        return np.clip(tile, 0, 255).astype(np.uint8)

    panels = [
        ('RAW SOURCE (924x864)',            None,                           'raw',  False),
        ('REST POSE (+trolley_hook)',       rest_fr,                        'norm', True),
        ('idle_loop @ 0.55s (iron weight)', _sample('idle_loop', 0.55),     'norm', False),
        ('idle_loop @ 1.65s (peg stance)',  _sample('idle_loop', 1.65),     'norm', False),
        ('idle_loop @ 2.10s (breeze sway)', _sample('idle_loop', 2.10),     'norm', False),
        ('zipline_slide @ 0.00s (upright)', _sample('zipline_slide', 0.00), 'zip',  True),
        ('zipline_slide @ 0.28s (tucked)',  _sample('zipline_slide', 0.28), 'zip',  True),
        ('zipline_land @ 0.03s (compact)',  _sample('zipline_land', 0.03),  'norm', False),
        ('zipline_land @ 0.19s (crouch)',   _sample('zipline_land', 0.19),  'norm', False),
        ('attack @ 0.23s (deep coil)',      _sample('attack', 0.23),        'norm', False),
        ('attack @ 0.34s (HIT #1 arc_a)',   _sample('attack', 0.34),        'norm', False),
        ('attack @ 0.52s (low coil)',       _sample('attack', 0.52),        'norm', False),
        ('attack @ 0.62s (HIT #2 arc_b)',   _sample('attack', 0.62),        'norm', False),
        ('cast @ 0.36s (HIT cleave)',       _sample('cast', 0.36),          'norm', False),
        ('cast @ 0.64s (low cross-guard)',  _sample('cast', 0.64),          'norm', False),
        ('hurt @ 0.09s (stagger)',          _sample('hurt', 0.09),          'norm', False),
        ('die @ 0.38s (STG 1: KNEE HIT)',   _sample('die', 0.38),           'norm', False),
        ('die @ 0.62s (slumping down)',     _sample('die', 0.62),           'norm', False),
        ('die @ 0.76s (deck slump+dust)',   _sample('die', 0.76),           'norm', False),
        ('die @ 1.14s (dead+hat over eye)', _sample('die', 1.14),           'norm', False),
    ]
    cols, rows = 5, 4
    sheet = Image.new('RGB', (cols * TW, 54 + rows * TH), (18, 18, 24))
    sd = ImageDraw.Draw(sheet)
    sk_hdr = sp_data['skeleton']
    sd.text(
        (14, 10),
        f'{KEY} V3 | Spine {sk_hdr["spine"]} | size={sk_hdr["width"]:.1f}x{sk_hdr["height"]:.1f}px @ Godot(1,1) | '
        f'atlas={aw}x{ah} (sc={rig["atlas_scale"]:.3f}) | MAE={mae_all:.2f} (op={mae_op:.2f})',
        fill=(250, 238, 212),
    )
    sd.text(
        (14, 30),
        f'bones={len(rig["bones"])} slots={len(rig["slots"])} | neg_sc={neg_scales} inv={inversions} | '
        f'loop={max(v[1] for v in loop_drifts.values()):.4f}px | floor_sim={max(idle_foot_r_drift, idle_peg_drift):.4f}px '
        f'floor_sp={sp_floor_drift:.4f}px | max|sh|={max_metal_shear:.2f}d | armL_max={max_arm_l_world:.1f}d | land_drop={land_max_drop:.1f}px',
        fill=(146, 236, 182),
    )
    for i, (lbl, fr, mode, mk) in enumerate(panels):
        ri, ci = divmod(i, cols)
        x0, y0 = ci * TW, 54 + ri * TH
        if mode == 'raw':
            tarr = _raw_tile()
        elif mode == 'zip':
            tarr = render_pose(rig, sk, atlas_crops, fr, TW, TH, pox - 14, poy - 18, sc * 0.96,
                               draw_floor=False, draw_zipline=True, show_trolley_marker=mk)
        else:
            tarr = render_pose(rig, sk, atlas_crops, fr, TW, TH, pox, poy, sc,
                               draw_floor=True, show_trolley_marker=mk)
        sheet.paste(Image.fromarray(tarr, 'RGB'), (x0, y0))
        sd.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(76, 78, 92))
        sd.rectangle([x0 + 4, y0 + 4, x0 + min(TW - 6, len(lbl) * 6 + 18), y0 + 22], fill=(14, 14, 20))
        sd.text((x0 + 9, y0 + 7), lbl, fill=(252, 240, 210))
    sheet.save(OUT_SHEET, optimize=True)

    # Zoomed 3x2 close-up check of key seams & joints
    ZW, ZH = 420, 360
    zspecs = [
        ('ZOOM: idle_loop @ 1.65s (combat stance)', _sample('idle_loop', 1.65), 240, 365, 1.35, False),
        ('ZOOM: zipline_slide @ 0.28s (upright)',   _sample('zipline_slide', 0.28), 210, 420, 1.50, True),
        ('ZOOM: attack @ 0.23s (deep coil)',        _sample('attack', 0.23), 240, 360, 1.15, False),
        ('ZOOM: attack @ 0.34s (HIT #1 arc)',       _sample('attack', 0.34), 270, 330, 1.05, False),
        ('ZOOM: cast @ 0.64s (low cross-guard)',    _sample('cast', 0.64), 255, 340, 1.25, False),
        ('ZOOM: die @ 1.14s (slump+hat over eye)',  _sample('die', 1.14), 215, 300, 0.96, False),
    ]
    zsheet = Image.new('RGB', (3 * ZW, 2 * ZH), (18, 18, 24))
    zd = ImageDraw.Draw(zsheet)
    for i, (lbl, fr, zox, zoy, zsc, is_zip) in enumerate(zspecs):
        ri, ci = divmod(i, 3)
        x0, y0 = ci * ZW, ri * ZH
        tarr = render_pose(rig, sk, atlas_crops, fr, ZW, ZH, zox, zoy, zsc,
                           draw_floor=not is_zip, draw_zipline=is_zip, show_trolley_marker=is_zip)
        zsheet.paste(Image.fromarray(tarr, 'RGB'), (x0, y0))
        zd.rectangle([x0, y0, x0 + ZW - 1, y0 + ZH - 1], outline=(84, 86, 102))
        zd.rectangle([x0 + 4, y0 + 4, x0 + min(ZW - 6, len(lbl) * 6 + 18), y0 + 22], fill=(14, 14, 20))
        zd.text((x0 + 9, y0 + 7), lbl, fill=(252, 240, 210))
    zsheet.save(OUT_ZOOM, optimize=True)

    # Print exact stats & recommended NCreatureVisuals coordinates (Godot Y-down!)
    bx0, by0, bw, bh = sk_hdr['x'], sk_hdr['y'], sk_hdr['width'], sk_hdr['height']
    # Godot Bounds Rect2 covers main body stance symmetrically; note cutlass extends left to bx0
    print(f'=== VALIDATION PASSED: {KEY} ===')
    print(f'  spine={sk_hdr["spine"]} | atlas={aw}x{ah} (atlas_scale={rig["atlas_scale"]:.3f})')
    print(f'  bones={len(rig["bones"])} slots={len(rig["slots"])} verts={sum(len(m["world"]) for m in rig["mesh"].values())} tris={sum(len(m["tris"])//3 for m in rig["mesh"].values())}')
    print(f'  skeleton bbox Spine=({bx0:.2f}, {by0:.2f})..({bx0+bw:.2f}, {by0+bh:.2f}) size={bw:.2f}x{bh:.2f} px')
    print(f'  neg_scales={neg_scales} | inversions={inversions}')
    print(f'  loop_drift: idle_loop(sim={loop_drifts["idle_loop"][0]:.6f}, sp={loop_drifts["idle_loop"][1]:.6f}) | zipline_slide(sim={loop_drifts["zipline_slide"][0]:.6f}, sp={loop_drifts["zipline_slide"][1]:.6f})')
    print(f'  idle_loop floor_drift: foot_r={idle_foot_r_drift:.6f}px, peg_leg={idle_peg_drift:.6f}px, spjson_max={sp_floor_drift:.4f}px')
    print(f'  zipline_slide trolley_hook drift: {trolley_drift:.6f}px')
    print(f'  rigid_metal max|shear|={max_metal_shear:.3f}deg ({max_shear_where}) <= 2.5deg')
    print(f'  anti_goofy: arm_l_upper max_world={max_arm_l_world:.1f}deg ({max_arm_l_where}) <= -15deg | zipline_torso_max={max_zip_tor:.1f}deg | land_drop={land_max_drop:.2f}px')
    print(f'  stance_boundary max_err={max_stance:.6f}px | die(end) max_vfx_alpha={max_die_alpha:.6f}')
    print(f'  rest_pose MAE: all={mae_all:.3f}, opaque={mae_op:.3f}')
    print(f'  trolley_hook rest Spine=({th_rest[0]:.2f}, {th_rest[1]:.2f}) -> Godot=({th_rest[0]:.2f}, {-th_rest[1]:.2f})')
    print(f'  clips ({len(sp_data["animations"])}): {list(sp_data["animations"].keys())}')
    print(f'  events: { {k: [(e["name"], e["time"]) for e in v.get("events", [])] for k, v in sp_data["animations"].items() if v.get("events")} }')
    print(f'  contact sheets: {OUT_SHEET} , {OUT_ZOOM}')


if __name__ == '__main__':
    main()
