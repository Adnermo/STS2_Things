"""Dense 60Hz Spine 4.2 Validator & Preview Contact-Sheet Renderer for ThingsTimewarpPocketwatch V3.

Verifies across ALL 9 clips at 60Hz:
  1. Spine 4.2 schema, 0 NaN/Inf, normalized mesh weights, 0 triangle inversions, 0 negative bone scales.
  2. Exact 2-bone additive C# clock-hand contract:
       - `hour_hand`, `minute_hand`, `second_hand` present with ZERO Spine keyframes in ALL 9 clips!
       - `hour_hand_fx`, `minute_hand_fx`, `second_hand_fx` settle to exact `0 mod 360 deg` on all non-death clips!
  3. Exact 0.00px loop closure on `idle_loop`, exact 0.00px boundary continuity back to `idle_loop(0)`
     on all non-death clips, and 0.00px end-settle jitter on `die` (1.20s..1.35s).
  4. Exact 6 packaged event timestamps matching `ThingsTimewarpPocketwatch.cs`:
       reverberate(hit_1@0.36, hit_2@0.68, hit_3@1.00), ripple(release@0.56),
       pendulum_slam(hit@0.58), midnight_chime(release@0.52).
  5. Hovering ground-clearance audit across `idle_loop` & `die` closed-lid rest check (`min_y >= +4.0px`,
     `watch_lid_outer` flush shut!).
  6. Renders:
       - `out/preview_sheet.png`  (20-pose 5x4 contact sheet covering ALL 9 clips & key horological beats!)
       - `out/motion_strip.png`   (16-frame dense sequential strip: summon closed->pop, ripple armor->rewind,
                                   reverberate Tick/Tock/CLAP, slam untangled hoist->cleave & die lid-close!)
       - `out/closeup_audit.png`  (6-panel 3x2 high-res seam, 3D lid transition, live 3-hand C# ClockSync,
                                   untangled hoist, and closed-lid death rest verification!)
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))

import anims  # noqa: E402

OUT_DIR = HERE / 'out'
PARTS_DIR = HERE / 'parts'
SPJSON = ROOT / 'STS2_Things/animations/monsters/timewarp_pocketwatch/timewarp_pocketwatch.spjson'


def eval_curve(keys, t: float, prop: str, default: float = 0.0) -> float:
    if not keys:
        return default
    t0 = keys[0].get('time', 0.0)
    tn = keys[-1].get('time', 0.0)
    if t <= t0:
        return keys[0].get(prop, default)
    if t >= tn:
        return keys[-1].get(prop, default)
    for i in range(len(keys) - 1):
        a, b = keys[i], keys[i + 1]
        ta = a.get('time', 0.0)
        tb = b.get('time', 0.0)
        if ta <= t <= tb:
            u = (t - ta) / max(tb - ta, 1e-9)
            va = a.get(prop, default)
            vb = b.get(prop, default)
            return va + (vb - va) * u
    return keys[-1].get(prop, default)


def parse_hex_rgba(s: str):
    return (
        int(s[0:2], 16) / 255.0,
        int(s[2:4], 16) / 255.0,
        int(s[4:6], 16) / 255.0,
        int(s[6:8], 16) / 255.0,
    )


def eval_slot_rgba(slot_def, anim_slots, t: float):
    sname = slot_def['name']
    default_col = parse_hex_rgba(slot_def.get('color', 'ffffffff'))
    stl = anim_slots.get(sname)
    if not stl or 'rgba' not in stl:
        return default_col
    ks = stl['rgba']
    if not ks:
        return default_col
    if t <= ks[0].get('time', 0.0):
        return parse_hex_rgba(ks[0]['color'])
    if t >= ks[-1].get('time', 0.0):
        return parse_hex_rgba(ks[-1]['color'])
    for i in range(len(ks) - 1):
        t0 = ks[i].get('time', 0.0)
        t1 = ks[i + 1].get('time', 0.0)
        if t0 <= t < t1:
            c0 = parse_hex_rgba(ks[i]['color'])
            if ks[i].get('curve') == 'stepped':
                return c0
            u = (t - t0) / max(t1 - t0, 1e-9)
            c1 = parse_hex_rgba(ks[i + 1]['color'])
            return tuple(c0[j] + (c1[j] - c0[j]) * u for j in range(4))
        elif abs(t - t1) <= 1e-9:
            return parse_hex_rgba(ks[i + 1]['color'])
    return parse_hex_rgba(ks[-1]['color'])


def eval_slot_attachment(slot_def, anim_slots, t: float):
    sname = slot_def['name']
    default_att = slot_def.get('attachment', None)
    stl = anim_slots.get(sname)
    if not stl or 'attachment' not in stl:
        return default_att
    ks = stl['attachment']
    if not ks:
        return default_att
    chosen = default_att
    for k in ks:
        kt = float(k.get('time', 0.0))
        if kt <= t + 1e-6:
            chosen = k.get('name', None)
        else:
            break
    return chosen


def eval_setup_world(data):
    world = {}
    for b in data['bones']:
        name = b['name']
        bx = b.get('x', 0.0)
        by = b.get('y', 0.0)
        br = b.get('rotation', 0.0)
        bsx = b.get('scaleX', 1.0)
        bsy = b.get('scaleY', 1.0)
        rad = math.radians(br)
        c, s = math.cos(rad), math.sin(rad)
        la, lb, lc, ld = c * bsx, -s * bsy, s * bsx, c * bsy
        if b.get('parent') is None:
            world[name] = (la, lb, lc, ld, bx, by)
        else:
            pa, pb, pc, pd, px, py = world[b['parent']]
            world[name] = (
                pa * la + pb * lc,
                pa * lb + pb * ld,
                pc * la + pd * lc,
                pc * lb + pd * ld,
                pa * bx + pb * by + px,
                pc * bx + pd * by + py,
            )
    return world


def eval_pose(data, anim_name: str, t: float, rot_overrides: dict[str, float] | None = None):
    anim = data['animations'][anim_name]
    bt = anim.get('bones', {})
    world = {}
    neg_scales = []
    nans = 0
    for b in data['bones']:
        name = b['name']
        bx = b.get('x', 0.0)
        by = b.get('y', 0.0)
        br = b.get('rotation', 0.0)
        bsx = b.get('scaleX', 1.0)
        bsy = b.get('scaleY', 1.0)
        shx = b.get('shearX', 0.0)
        shy = b.get('shearY', 0.0)
        tl = bt.get(name, {})
        if 'translate' in tl:
            bx += eval_curve(tl['translate'], t, 'x', 0.0)
            by += eval_curve(tl['translate'], t, 'y', 0.0)
        if 'rotate' in tl:
            br += eval_curve(tl['rotate'], t, 'value', 0.0)
        if 'scale' in tl:
            bsx *= eval_curve(tl['scale'], t, 'x', 1.0)
            bsy *= eval_curve(tl['scale'], t, 'y', 1.0)
        if 'shear' in tl:
            shx += eval_curve(tl['shear'], t, 'x', 0.0)
            shy += eval_curve(tl['shear'], t, 'y', 0.0)
        if rot_overrides and name in rot_overrides:
            br = rot_overrides[name]
        if not all(math.isfinite(v) for v in (bx, by, br, bsx, bsy, shx, shy)):
            nans += 1
        if bsx <= 0.0 or bsy <= 0.0:
            neg_scales.append((name, bsx, bsy))
        ax = math.radians(br + shx)
        ay = math.radians(br + 90.0 + shy)
        la, lb = math.cos(ax) * bsx, math.cos(ay) * bsy
        lc, ld = math.sin(ax) * bsx, math.sin(ay) * bsy
        if b.get('parent') is None:
            world[name] = (la, lb, lc, ld, bx, by)
        else:
            pa, pb, pc, pd, px, py = world[b['parent']]
            wa = pa * la + pb * lc
            wb = pa * lb + pb * ld
            wc = pc * la + pd * lc
            wd = pc * lb + pd * ld
            wx = pa * bx + pb * by + px
            wy = pc * bx + pd * by + py
            world[name] = (wa, wb, wc, wd, wx, wy)

    anim_slots = anim.get('slots', {})
    slot_cols = {s['name']: eval_slot_rgba(s, anim_slots, t) for s in data['slots']}
    slot_atts = {s['name']: eval_slot_attachment(s, anim_slots, t) for s in data['slots']}
    return world, slot_cols, slot_atts, neg_scales, nans


def deform_mesh(att, bone_names, world):
    verts = att['vertices']
    n_uv = len(att['uvs']) // 2
    out = np.zeros((n_uv, 2), np.float32)
    if len(verts) == n_uv * 2:
        return None
    idx = 0
    for vi in range(n_uv):
        cnt = int(verts[idx])
        idx += 1
        wx = wy = 0.0
        for _ in range(cnt):
            bi = int(verts[idx])
            lx = verts[idx + 1]
            ly = verts[idx + 2]
            w = verts[idx + 3]
            idx += 4
            a, b, c, d, tx, ty = world[bone_names[bi]]
            wx += (a * lx + b * ly + tx) * w
            wy += (c * lx + d * ly + ty) * w
        out[vi, 0] = wx
        out[vi, 1] = wy
    return out


def render_frame(data, bone_names, parts_imgs, anim_name: str, t: float,
                 W: int = 520, H: int = 380, scale: float = 0.275,
                 ox: int = 265, oy: int = 342, bg=(28, 32, 42), show_floor: bool = True,
                 rot_overrides: dict[str, float] | None = None):
    world, slot_cols, slot_atts, _, _ = eval_pose(data, anim_name, t, rot_overrides=rot_overrides)
    canvas = np.full((H, W, 3), bg, np.float32)
    if show_floor:
        cv2.line(canvas, (0, oy), (W, oy), (96, 108, 134), 1)
    skin = data['skins'][0]['attachments']
    for slot in data['slots']:
        sname = slot['name']
        aname = slot_atts.get(sname)
        if not aname:
            continue
        r, g, b, alpha = slot_cols[sname]
        if alpha < 0.01:
            continue
        is_add = slot.get('blend') == 'additive'
        att = skin[sname][aname]
        img = parts_imgs[aname]
        ih, iw = img.shape[:2]
        uvs = np.array(att['uvs'], np.float32).reshape(-1, 2)
        src_pts = np.stack([uvs[:, 0] * iw, uvs[:, 1] * ih], axis=1)
        pts_w = deform_mesh(att, bone_names, world)
        if pts_w is None:
            raw = np.array(att['vertices'], np.float32).reshape(-1, 2)
            a, b0, c0, d0, tx, ty = world[slot['bone']]
            pts_w = np.stack([a * raw[:, 0] + b0 * raw[:, 1] + tx, c0 * raw[:, 0] + d0 * raw[:, 1] + ty], axis=1)
        dst_pts = np.stack([ox + pts_w[:, 0] * scale, oy - pts_w[:, 1] * scale], axis=1).astype(np.float32)
        tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
        tint_rgb = np.array([r, g, b], np.float32)

        bx0 = max(0, int(math.floor(dst_pts[:, 0].min())))
        bx1 = min(W, int(math.ceil(dst_pts[:, 0].max())) + 1)
        by0 = max(0, int(math.floor(dst_pts[:, 1].min())))
        by1 = min(H, int(math.ceil(dst_pts[:, 1].max())) + 1)
        if bx1 <= bx0 or by1 <= by0:
            continue
        bw, bh = bx1 - bx0, by1 - by0
        slot_col = np.zeros((bh, bw, 3), np.float32)
        slot_a = np.zeros((bh, bw, 1), np.float32)
        for tri in tris:
            s_tri = src_pts[tri]
            d_tri = dst_pts[tri]
            x0 = max(bx0, int(math.floor(d_tri[:, 0].min())))
            x1 = min(bx1, int(math.ceil(d_tri[:, 0].max())) + 1)
            y0 = max(by0, int(math.floor(d_tri[:, 1].min())))
            y1 = min(by1, int(math.ceil(d_tri[:, 1].max())) + 1)
            if x1 <= x0 or y1 <= y0:
                continue
            sx0 = max(0, int(math.floor(s_tri[:, 0].min())))
            sx1 = min(iw, int(math.ceil(s_tri[:, 0].max())) + 1)
            sy0 = max(0, int(math.floor(s_tri[:, 1].min())))
            sy1 = min(ih, int(math.ceil(s_tri[:, 1].max())) + 1)
            if sx1 <= sx0 or sy1 <= sy0:
                continue
            sub_img = img[sy0:sy1, sx0:sx1]
            s_loc = s_tri - np.array([sx0, sy0], np.float32)
            d_loc = d_tri - np.array([x0, y0], np.float32)
            M = cv2.getAffineTransform(s_loc, d_loc)
            warped = cv2.warpAffine(
                sub_img, M, (x1 - x0, y1 - y0),
                flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
            )
            mask = np.zeros((y1 - y0, x1 - x0), np.uint8)
            cv2.fillConvexPoly(mask, np.round(d_loc).astype(np.int32), 255)
            wa = (warped[..., 3:4].astype(np.float32) / 255.0) * (mask[..., None].astype(np.float32) / 255.0) * alpha
            lx0, lx1, ly0, ly1 = x0 - bx0, x1 - bx0, y0 - by0, y1 - by0
            better = wa > slot_a[ly0:ly1, lx0:lx1]
            slot_a[ly0:ly1, lx0:lx1] = np.where(better, wa, slot_a[ly0:ly1, lx0:lx1])
            slot_col[ly0:ly1, lx0:lx1] = np.where(
                better, warped[..., :3].astype(np.float32) * tint_rgb, slot_col[ly0:ly1, lx0:lx1]
            )

        roi = canvas[by0:by1, bx0:bx1]
        if is_add:
            canvas[by0:by1, bx0:bx1] = roi + slot_col * slot_a
        else:
            canvas[by0:by1, bx0:bx1] = slot_col * slot_a + roi * (1.0 - slot_a)
    return np.clip(canvas, 0, 255).astype(np.uint8)


def main() -> None:
    assert SPJSON.exists(), f'Packaged spjson not found: {SPJSON} (run package.py first!)'
    data = json.loads(SPJSON.read_text('utf-8'))
    assert data['skeleton']['spine'].startswith('4.2'), f"Expected Spine 4.2, got {data['skeleton']['spine']}"
    bone_names = [b['name'] for b in data['bones']]

    # 0. CRITICAL V3 Additive C# Hand Contract Check across ALL 9 CLIPS!
    cs_owned_hands = ('hour_hand', 'minute_hand', 'second_hand')
    fx_hands = ('hour_hand_fx', 'minute_hand_fx', 'second_hand_fx')
    for hb in cs_owned_hands + fx_hands:
        assert hb in bone_names, f'Missing required V3 hand bone: {hb}'
    for clip_name, clip_data in data['animations'].items():
        bmap = clip_data.get('bones', {})
        for hb in cs_owned_hands:
            assert hb not in bmap, f'CRITICAL C# CONTRACT VIOLATION: `{hb}` is keyframed in `{clip_name}`!'
        if clip_name != 'die':
            dur_c = anims.ANIMS[clip_name][0]
            for fxb in fx_hands:
                tl = bmap.get(fxb, {})
                if 'rotate' in tl:
                    end_r = eval_curve(tl['rotate'], dur_c, 'value', 0.0)
                    mod_err = abs(((end_r + 180.0) % 360.0) - 180.0)
                    assert mod_err < 0.15, f'`{fxb}` did not settle to 0 mod 360 in `{clip_name}`: end_r={end_r:.2f}'
    print('C# Additive Hand Contract PASS: hour_hand / minute_hand / second_hand have 0 keyframes across ALL 9 clips!')

    # Verify draw order puts watch_lid & watch_lid_outer IN FRONT of watch_case & all 3 hands
    slot_names = [s['name'] for s in data['slots']]
    assert slot_names.index('watch_lid') > slot_names.index('second_hand') > slot_names.index('watch_case'), \
        f'Invalid V3 draw order: {slot_names}'
    assert slot_names.index('watch_lid_outer') > slot_names.index('watch_lid'), \
        f'watch_lid_outer must be in front of watch_lid: {slot_names}'

    parts_imgs = {s['name']: np.asarray(Image.open(PARTS_DIR / f"{s['name']}.png").convert('RGBA')) for s in data['slots']}
    skin = data['skins'][0]['attachments']

    # 1. Verify exact 6 required events & timestamps
    expected_events = {
        'reverberate':    [('hit_1', 0.36), ('hit_2', 0.68), ('hit_3', 1.00)],
        'ripple':         [('release', 0.56)],
        'pendulum_slam':  [('hit', 0.58)],
        'midnight_chime': [('release', 0.52)],
    }
    for clip, evs in expected_events.items():
        actual = [(e['name'], round(float(e['time']), 4)) for e in data['animations'][clip].get('events', [])]
        assert actual == evs, f'Event mismatch in {clip}: expected {evs}, got {actual}'
    print('Events check PASS (6/6 exact):', expected_events)

    # 2. Weight normalization + setup-identity triangle orientation
    setup_world = eval_setup_world(data)
    rest_world, _, _, rest_neg, rest_nan = eval_pose(data, 'idle_loop', 0.0)
    assert rest_nan == 0, f'NaN detected in rest pose: {rest_nan}'
    assert not rest_neg, f'Negative scale in rest pose: {rest_neg}'
    rest_signs = {}
    rest_areas = {}
    total_verts = 0
    total_tris = 0
    for slot in data['slots']:
        sname = slot['name']
        for aname, att in skin[sname].items():
            verts = att['vertices']
            n_uv = len(att['uvs']) // 2
            total_verts += n_uv
            total_tris += len(att['triangles']) // 3
            if len(verts) != n_uv * 2:
                idx = 0
                for _ in range(n_uv):
                    cnt = int(verts[idx])
                    idx += 1
                    wsum = 0.0
                    for _ in range(cnt):
                        wsum += verts[idx + 3]
                        idx += 4
                    assert abs(wsum - 1.0) < 1e-3, f'Unnormalized weight in {sname}/{aname}: {wsum}'
            pts = deform_mesh(att, bone_names, setup_world)
            tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
            p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
            area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
            rest_signs[(sname, aname)] = np.sign(area)
            rest_areas[(sname, aname)] = float(np.abs(area).sum())

    # 3. Dense 60Hz validation across ALL 9 clips
    report = {
        'bones': len(data['bones']),
        'slots': len(data['slots']),
        'verts': total_verts,
        'tris': total_tris,
        'animations': {},
    }
    total_frames = 0
    total_inversions = 0
    total_neg_scales = 0
    total_nans = 0
    inv_details: dict[str, int] = {}

    for anim_name, (dur, is_loop) in anims.ANIMS.items():
        n_steps = max(30, int(round(dur * 60)))
        inversions = 0
        neg_cnt = 0
        min_area_ratio = 999.0
        for step in range(n_steps + 1):
            t = dur * step / n_steps
            total_frames += 1
            world, slot_cols, slot_atts, neg_scales, nans = eval_pose(data, anim_name, t)
            total_nans += nans
            if neg_scales:
                neg_cnt += len(neg_scales)
                total_neg_scales += len(neg_scales)
            for slot in data['slots']:
                sname = slot['name']
                aname = slot_atts.get(sname)
                if not aname or slot_cols[sname][3] < 0.02:
                    continue
                att = skin[sname][aname]
                pts = deform_mesh(att, bone_names, world)
                tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
                flipped = (np.sign(area) * rest_signs[(sname, aname)] < 0) & (np.abs(area) > 0.5)
                cnt_flip = int(flipped.sum())
                if cnt_flip > 0:
                    inversions += cnt_flip
                    inv_details[f'{anim_name}:{sname}'] = inv_details.get(f'{anim_name}:{sname}', 0) + cnt_flip
                ratio = float(np.abs(area).sum()) / max(rest_areas[(sname, aname)], 1e-6)
                if ratio < min_area_ratio:
                    min_area_ratio = ratio
        total_inversions += inversions

        w0, _, _, _, _ = eval_pose(data, anim_name, 0.0)
        w1, _, _, _, _ = eval_pose(data, anim_name, dur)
        if anim_name == 'die':
            w_pre, _, _, _, _ = eval_pose(data, anim_name, 1.20)
            end_err = max(math.hypot(w1[b][4] - w_pre[b][4], w1[b][5] - w_pre[b][5]) for b in bone_names)
            start_err = max(math.hypot(w0[b][4] - rest_world[b][4], w0[b][5] - rest_world[b][5]) for b in bone_names)
        elif is_loop:
            end_err = max(math.hypot(w1[b][4] - w0[b][4], w1[b][5] - w0[b][5]) for b in bone_names)
            start_err = 0.0
        else:
            end_err = max(math.hypot(w1[b][4] - rest_world[b][4], w1[b][5] - rest_world[b][5]) for b in bone_names)
            start_err = (
                0.0 if anim_name in anims.COLD_START else
                max(math.hypot(w0[b][4] - rest_world[b][4], w0[b][5] - rest_world[b][5]) for b in bone_names)
            )
        report['animations'][anim_name] = {
            'duration': dur,
            'loop': is_loop,
            'frames_checked': n_steps + 1,
            'inversions': inversions,
            'negative_scales': neg_cnt,
            'min_area_ratio': round(min_area_ratio, 4),
            'start_err_px': round(start_err, 3),
            'end_err_px': round(end_err, 3),
        }
        print(
            f'  {anim_name:15s}: frames={n_steps+1:3d} inv={inversions} neg={neg_cnt} '
            f'min_area={min_area_ratio:.4f} start_err={start_err:.2f}px end_err={end_err:.2f}px'
        )
        assert end_err < 0.05, f'{anim_name} failed end continuity/jitter check: {end_err:.3f}px'
        assert start_err < 0.05, f'{anim_name} failed start continuity check: {start_err:.3f}px'

    # 4. Hovering clearance audit (idle_loop) & Closed-lid floor collapse audit (die @ 1.20s & 1.35s)
    idle_dur = anims.ANIMS['idle_loop'][0]
    idle_steps = int(round(idle_dur * 60))
    idle_min_ys = []
    idle_low_slots: set[str] = set()
    for step in range(idle_steps + 1):
        w_i, cols_i, atts_i, _, _ = eval_pose(data, 'idle_loop', idle_dur * step / idle_steps)
        slot_mins = {
            s['name']: float(deform_mesh(skin[s['name']][atts_i[s['name']]], bone_names, w_i)[:, 1].min())
            for s in data['slots']
            if atts_i.get(s['name']) and cols_i[s['name']][3] >= 0.05 and not s['name'].startswith('fx_')
        }
        low_s = min(slot_mins, key=slot_mins.get)
        idle_low_slots.add(low_s)
        idle_min_ys.append(slot_mins[low_s])
    print(
        f'Hover audit [idle_loop]: lowest min_y range = [{min(idle_min_ys):.1f}..{max(idle_min_ys):.1f}] '
        f'Spine units above y=0 (lowest slots: {sorted(idle_low_slots)})'
    )
    report['hover_idle_min_y_range'] = [round(min(idle_min_ys), 1), round(max(idle_min_ys), 1)]
    report['hover_idle_lowest_slots'] = sorted(idle_low_slots)
    assert 65.0 <= min(idle_min_ys) and max(idle_min_ys) <= 116.0, \
        f'idle_loop hover out of target range: [{min(idle_min_ys):.1f}..{max(idle_min_ys):.1f}]'

    for label, cname, ts in [('idle_rest', 'idle_loop', 0.0), ('die_120', 'die', 1.20), ('die_end', 'die', 1.35)]:
        w_chk, cols_chk, atts_chk, _, _ = eval_pose(data, cname, ts)
        min_y_by_slot = {}
        for slot in data['slots']:
            sn = slot['name']
            aname = atts_chk.get(sn)
            if not aname or cols_chk[sn][3] < 0.05 or sn.startswith('fx_'):
                continue
            pts = deform_mesh(skin[sn][aname], bone_names, w_chk)
            min_y_by_slot[sn] = round(float(pts[:, 1].min()), 1)
        lowest_slot = min(min_y_by_slot, key=min_y_by_slot.get)
        print(f'Ground audit [{label}]: lowest={lowest_slot} y={min_y_by_slot[lowest_slot]:.1f}px')
        report[f'ground_{label}'] = {'lowest_slot': lowest_slot, 'min_y': min_y_by_slot[lowest_slot], 'by_slot': min_y_by_slot}
        if label.startswith('die_'):
            assert cols_chk['watch_lid_outer'][3] >= 0.99 and cols_chk['watch_lid'][3] <= 0.01, \
                f'die final rest must have watch_lid_outer flush shut! got outer={cols_chk["watch_lid_outer"][3]:.2f}, open={cols_chk["watch_lid"][3]:.2f}'

    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert total_nans == 0, f'NaN bone transforms: {total_nans}'
    assert total_neg_scales == 0, f'Negative bone scales: {total_neg_scales}'
    assert total_inversions == 0, f'Triangle inversions: {total_inversions} ({inv_details})'
    assert report['ground_die_120']['min_y'] >= 4.0, f"die@1.20s too low (<+4px): {report['ground_die_120']}"
    assert report['ground_die_end']['min_y'] >= 4.0, f"die@1.35s too low (<+4px): {report['ground_die_end']}"
    print(
        f'V3 MOTION VALIDATION PASS: {total_frames} 60Hz frames, 0 NaN, 0 inversions, 0 neg scales, '
        f'{len(data["bones"])} bones, {len(data["slots"])} slots, {total_verts} verts, {total_tris} tris, {len(data["animations"])} clips!'
    )

    # 5. Render 20-pose (5x4) contact sheet covering ALL 9 clips & key horological beats (`out/preview_sheet.png`)
    shots = [
        ('idle_loop',      0.00, 'idle_loop 0.00s (12:00 3-hand rest)'),
        ('idle_loop',      0.25, 'idle_loop 0.25s (pend +26, counter-rock)'),
        ('idle_loop',      0.75, 'idle_loop 0.75s (pend -26, beat 2 lock)'),
        ('summon',         0.24, 'summon 0.24s (CLOSED hunter case!)'),

        ('summon',         0.51, 'summon 0.51s (crown click -> POP OPEN!)'),
        ('reverberate',    0.36, 'reverberate 0.36s (HIT_1 half-clap!)'),
        ('reverberate',    0.68, 'reverberate 0.68s (HIT_2 edge-on clap!)'),
        ('reverberate',    1.00, 'reverberate 1.00s (HIT_3 CLOSED FIST!)'),

        ('ripple',         0.42, 'ripple 0.42s (3-click ARMORED SHUT!)'),
        ('ripple',         0.56, 'ripple 0.56s (RELEASE fling + rewind!)'),
        ('ripple',         0.72, 'ripple 0.72s (twin clock shockwave!)'),
        ('pendulum_slam',  0.40, 'pend_slam 0.40s (hoist +62 UNTANGLED!)'),

        ('pendulum_slam',  0.58, 'pend_slam 0.58s (HIT -76 + clear slash!)'),
        ('midnight_chime', 0.38, 'chime 0.38s (23:59 half-shut tremor!)'),
        ('midnight_chime', 0.54, 'chime 0.54s (00:00 BELL MAX OPEN!)'),
        ('midnight_chime', 0.78, 'chime 0.78s (cathedral bell wave!)'),

        ('hurt',           0.19, 'hurt 0.19s (top-bow knock + lid clatter)'),
        ('die',            0.98, 'die 0.98s (lid tipping past edge-on)'),
        ('die',            1.25, 'die 1.25s (DEAD SHUT y>=+4px!)'),
        ('revive',         0.56, 'revive 0.56s (rewind rise + lid pop!)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=520, H=380, scale=0.275, ox=270, oy=344)
        cv2.putText(fr, label, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (255, 238, 188), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (519, 379), (74, 80, 96), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(5)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    print('Saved 20-pose out/preview_sheet.png')

    # 6. Render 16-Frame Dense Horological Transition Strip (`out/motion_strip.png`)
    strip_w = 2400
    w4, h4 = strip_w // 4, 380

    def build_row4(shots4, sc=0.275, oy=344):
        out4 = []
        for aname, ts, label in shots4:
            fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=w4, H=h4, scale=sc, ox=w4 // 2 + 12, oy=oy)
            cv2.putText(fr, label, (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.47, (255, 240, 185), 1, cv2.LINE_AA)
            cv2.rectangle(fr, (0, 0), (w4 - 1, h4 - 1), (84, 92, 110), 1)
            out4.append(fr)
        return np.hstack(out4)

    row1 = build_row4([
        ('summon', 0.22, 'SUMMON 0.22s (CLOSED brass case)'),
        ('summon', 0.32, 'SUMMON 0.32s (crown CLICK down!)'),
        ('summon', 0.41, 'SUMMON 0.41s (3D edge-on swap!)'),
        ('summon', 0.51, 'SUMMON 0.51s (SPRING POP OPEN!)'),
    ])
    row2 = build_row4([
        ('ripple', 0.14, 'RIPPLE 0.14s (click 1 closing)'),
        ('ripple', 0.42, 'RIPPLE 0.42s (ARMOR FLUSH SHUT!)'),
        ('ripple', 0.58, 'RIPPLE 0.58s (FLING OPEN + REWIND)'),
        ('ripple', 0.74, 'RIPPLE 0.74s (twin shockwave!)'),
    ])
    row3 = build_row4([
        ('reverberate', 0.36, 'REVERB 0.36s (HIT_1 half-clap)'),
        ('reverberate', 0.68, 'REVERB 0.68s (HIT_2 edge-clap)'),
        ('reverberate', 1.00, 'REVERB 1.00s (HIT_3 CLOSED FIST!)'),
        ('reverberate', 1.21, 'REVERB 1.21s (spring back open!)'),
    ])
    row4 = build_row4([
        ('pendulum_slam', 0.40, 'SLAM 0.40s (hoist +62 untangled!)'),
        ('pendulum_slam', 0.58, 'SLAM 0.58s (cleave -76 + smear!)'),
        ('die',           0.98, 'DIE 0.98s (lid tipping edge-on)'),
        ('die',           1.25, 'DIE 1.25s (CLOSED-LID FLOOR REST!)'),
    ])
    Image.fromarray(np.vstack([row1, row2, row3, row4])).save(OUT_DIR / 'motion_strip.png')
    print('Saved 16-frame dense sequential out/motion_strip.png')

    # 7. Render 6-Panel (3x2) High-Res Signature Seam, 3D Lid & Live 3-Hand Audit (`out/closeup_audit.png`)
    close_specs = [
        ('idle_loop',     0.00, '1. REST 00:00 (3 hands @ 12:00 + front hinge)',      0.44, 320, 485, None),
        ('idle_loop',     0.55, '2. LIVE C# 03:15:35 + ADDITIVE SPINE TICK!',         0.44, 320, 485,
         {'hour_hand': -97.5, 'minute_hand': -90.0, 'second_hand': -210.0}),
        ('ripple',        0.42, '3. 3D LID FLUSH CLOSED (watch_lid_outer dome!)',     0.44, 320, 495, None),
        ('reverberate',   0.36, '4. 3D LID HALF-CLAP (positive scale, 0 invert!)',    0.42, 345, 485, None),
        ('pendulum_slam', 0.40, '5. HOIST +62 deg (chain SWEPT UP, 0 tangle!)',       0.35, 285, 450, None),
        ('die',           1.25, '6. DIE CLOSED REST (1.25s, lid shut, y>=+4px!)',     0.42, 330, 425, None),
    ]
    ctiles = []
    for aname, ts, label, sc, ox, oy, rovr in close_specs:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=640, H=480, scale=sc, ox=ox, oy=oy, rot_overrides=rovr)
        cv2.putText(fr, label, (12, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (255, 240, 188), 2, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (639, 479), (86, 92, 110), 1)
        ctiles.append(fr)
    Image.fromarray(np.vstack([np.hstack(ctiles[:3]), np.hstack(ctiles[3:])])).save(OUT_DIR / 'closeup_audit.png')
    print('Saved 6-panel out/closeup_audit.png')


if __name__ == '__main__':
    main()
