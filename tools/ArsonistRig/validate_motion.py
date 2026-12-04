"""Dense-frame 60Hz Spine 4.2 validator, 20-pose contact sheet, & 4-panel extreme close-up audit for ThingsArsonist V2.

Verifies:
  1. Spine 4.2 schema, normalized mesh weights, 0 triangle inversions, and 0 negative bone scales
     across EVERY sampled 60Hz frame of ALL 9 clips.
  2. Exact 0.00px boundary continuity from every non-death clip end back to idle_loop(0) (and loop closure on idle_loop).
  3. Exact packaged event timestamps in STS2_Things/animations/monsters/arsonist/arsonist.spjson:
       cast(release) @ 0.64, attack(hit) @ 0.56,
       flame_burst(hit_1/hit_2) @ 0.46/0.94, power_up(release) @ 0.66.
  4. Renders high-res 20-pose (4x5) contact sheet `out/preview_sheet.png` + 4-panel high-res
     `out/flame_closeup.png` showing valve-crank, blast-recoil, pressure-pump, and floor-collapse seam audits!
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
SHARED = HERE.parent / 'CaveMawRig'
ROOT = HERE.parents[1]
sys.path.insert(0, str(SHARED))
sys.path.insert(0, str(HERE))

import anims

OUT_DIR = HERE / 'out'
PARTS_DIR = HERE / 'parts'
SPJSON = ROOT / 'STS2_Things/animations/monsters/arsonist/arsonist.spjson'


def eval_curve(keys, t, prop, default=0.0):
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


def eval_curve_scale(keys, t, prop):
    return eval_curve(keys, t, prop, default=1.0)


def parse_hex_rgba(s: str):
    return (
        int(s[0:2], 16) / 255.0,
        int(s[2:4], 16) / 255.0,
        int(s[4:6], 16) / 255.0,
        int(s[6:8], 16) / 255.0,
    )


def eval_slot_rgba(slot_def, anim_slots, t):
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
        if t0 <= t <= t1:
            u = (t - t0) / max(t1 - t0, 1e-9)
            c0 = parse_hex_rgba(ks[i]['color'])
            c1 = parse_hex_rgba(ks[i + 1]['color'])
            return tuple(c0[j] + (c1[j] - c0[j]) * u for j in range(4))
    return parse_hex_rgba(ks[-1]['color'])


def eval_pose(data, anim_name, t):
    anim = data['animations'][anim_name]
    bt = anim.get('bones', {})
    world = {}
    neg_scales = []
    for b in data['bones']:
        name = b['name']
        bx = b.get('x', 0.0)
        by = b.get('y', 0.0)
        br = b.get('rotation', 0.0)
        bsx = b.get('scaleX', 1.0)
        bsy = b.get('scaleY', 1.0)
        tl = bt.get(name, {})
        if 'translate' in tl:
            bx += eval_curve(tl['translate'], t, 'x')
            by += eval_curve(tl['translate'], t, 'y')
        if 'rotate' in tl:
            br += eval_curve(tl['rotate'], t, 'value')
        if 'scale' in tl:
            bsx *= eval_curve_scale(tl['scale'], t, 'x')
            bsy *= eval_curve_scale(tl['scale'], t, 'y')
        if bsx <= 0.0 or bsy <= 0.0:
            neg_scales.append((name, bsx, bsy))
        rad = math.radians(br)
        c, s = math.cos(rad), math.sin(rad)
        la, lb = c * bsx, -s * bsy
        lc, ld = s * bsx, c * bsy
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
    return world, slot_cols, neg_scales


def deform_mesh(att, bone_names, world):
    verts = att['vertices']
    n_uv = len(att['uvs']) // 2
    out = np.zeros((n_uv, 2), np.float32)
    if len(verts) == n_uv * 2:
        return None
    idx = 0
    for vi in range(n_uv):
        cnt = int(verts[idx]); idx += 1
        wx = wy = 0.0
        for _ in range(cnt):
            bi = int(verts[idx]); lx = verts[idx + 1]; ly = verts[idx + 2]; w = verts[idx + 3]
            idx += 4
            a, b, c, d, tx, ty = world[bone_names[bi]]
            wx += (a * lx + b * ly + tx) * w
            wy += (c * lx + d * ly + ty) * w
        out[vi, 0] = wx
        out[vi, 1] = wy
    return out


def render_frame(data, bone_names, parts_imgs, anim_name, t,
                 W=640, H=400, scale=0.28, ox=470, oy=356, bg=(28, 32, 42), show_floor=True):
    world, slot_cols, _ = eval_pose(data, anim_name, t)
    canvas = np.full((H, W, 3), bg, np.float32)
    if show_floor:
        cv2.line(canvas, (0, oy), (W, oy), (82, 90, 112), 1)
    skin = data['skins'][0]['attachments']
    for slot in data['slots']:
        sname = slot['name']
        r, g, b, alpha = slot_cols[sname]
        if alpha < 0.01:
            continue
        is_add = slot.get('blend') == 'additive'
        aname = slot['attachment']
        att = skin[sname][aname]
        img = parts_imgs[sname]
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
            warped = cv2.warpAffine(sub_img, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR,
                                    borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0))
            mask = np.zeros((y1 - y0, x1 - x0), np.uint8)
            cv2.fillConvexPoly(mask, np.round(d_loc).astype(np.int32), 255)
            wa = (warped[..., 3:4].astype(np.float32) / 255.0) * (mask[..., None].astype(np.float32) / 255.0) * alpha
            lx0, lx1, ly0, ly1 = x0 - bx0, x1 - bx0, y0 - by0, y1 - by0
            better = wa > slot_a[ly0:ly1, lx0:lx1]
            slot_a[ly0:ly1, lx0:lx1] = np.where(better, wa, slot_a[ly0:ly1, lx0:lx1])
            slot_col[ly0:ly1, lx0:lx1] = np.where(better, warped[..., :3].astype(np.float32) * tint_rgb, slot_col[ly0:ly1, lx0:lx1])

        roi = canvas[by0:by1, bx0:bx1]
        if is_add:
            canvas[by0:by1, bx0:bx1] = roi + slot_col * slot_a
        else:
            canvas[by0:by1, bx0:bx1] = slot_col * slot_a + roi * (1.0 - slot_a)
    return np.clip(canvas, 0, 255).astype(np.uint8)


def main():
    assert SPJSON.exists(), f'Packaged spjson not found: {SPJSON} (run package.py first!)'
    data = json.loads(SPJSON.read_text('utf-8'))
    assert data['skeleton']['spine'].startswith('4.2'), f"Expected Spine 4.2, got {data['skeleton']['spine']}"
    bone_names = [b['name'] for b in data['bones']]
    assert 'nozzle_muzzle' in bone_names, 'Missing required nozzle_muzzle bone!'
    parts_imgs = {s['name']: np.asarray(Image.open(PARTS_DIR / f"{s['name']}.png").convert('RGBA')) for s in data['slots']}
    skin = data['skins'][0]['attachments']

    # 1. Verify exact required events & timestamps
    expected_events = {
        'cast':        [('release', 0.64)],
        'attack':      [('hit', 0.56)],
        'flame_burst': [('hit_1', 0.46), ('hit_2', 0.94)],
        'power_up':    [('release', 0.66)],
    }
    for clip, evs in expected_events.items():
        actual = [(e['name'], round(float(e['time']), 4)) for e in data['animations'][clip].get('events', [])]
        assert actual == evs, f'Event mismatch in {clip}: expected {evs}, got {actual}'
    print('Events check PASS:', expected_events)

    # 2. Weight normalization + rest-pose triangle orientation
    rest_world, _, rest_neg = eval_pose(data, 'idle_loop', 0.0)
    assert not rest_neg, f'Negative scale in rest pose: {rest_neg}'
    rest_signs = {}
    rest_areas = {}
    for slot in data['slots']:
        sname = slot['name']
        att = skin[sname][slot['attachment']]
        verts = att['vertices']
        n_uv = len(att['uvs']) // 2
        if len(verts) != n_uv * 2:
            idx = 0
            for _ in range(n_uv):
                cnt = int(verts[idx]); idx += 1
                wsum = 0.0
                for _ in range(cnt):
                    wsum += verts[idx + 3]; idx += 4
                assert abs(wsum - 1.0) < 1e-3, f'Unnormalized weight in {sname}: {wsum}'
        pts = deform_mesh(att, bone_names, rest_world)
        if pts is None:
            raw = np.array(att['vertices'], np.float32).reshape(-1, 2)
            a, b, c, d, tx, ty = rest_world[slot['bone']]
            pts = np.stack([a * raw[:, 0] + b * raw[:, 1] + tx, c * raw[:, 0] + d * raw[:, 1] + ty], axis=1)
        tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
        rest_signs[sname] = np.sign(area)
        rest_areas[sname] = float(np.abs(area).sum())

    # 3. Dense 60Hz frame check: triangle inversions + negative scales + 0.00px boundary continuity
    report = {'bones': len(data['bones']), 'slots': len(data['slots']), 'animations': {}}
    total_frames = 0
    total_inversions = 0
    total_neg_scales = 0
    inv_details = {}
    for anim_name, (dur, is_loop) in anims.ANIMS.items():
        n_steps = max(30, int(round(dur * 60)))
        inversions = 0
        neg_cnt = 0
        min_area_ratio = 999.0
        for step in range(n_steps + 1):
            t = dur * step / n_steps
            total_frames += 1
            world, slot_cols, neg_scales = eval_pose(data, anim_name, t)
            if neg_scales:
                neg_cnt += len(neg_scales)
                total_neg_scales += len(neg_scales)
            for slot in data['slots']:
                sname = slot['name']
                if slot_cols[sname][3] < 0.02:
                    continue
                att = skin[sname][slot['attachment']]
                pts = deform_mesh(att, bone_names, world)
                if pts is None:
                    raw = np.array(att['vertices'], np.float32).reshape(-1, 2)
                    a, b, c, d, tx, ty = world[slot['bone']]
                    pts = np.stack([a * raw[:, 0] + b * raw[:, 1] + tx, c * raw[:, 0] + d * raw[:, 1] + ty], axis=1)
                tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
                flipped = (np.sign(area) * rest_signs[sname] < 0) & (np.abs(area) > 0.5)
                cnt_flip = int(flipped.sum())
                if cnt_flip > 0:
                    inversions += cnt_flip
                    inv_details[f'{anim_name}:{sname}'] = inv_details.get(f'{anim_name}:{sname}', 0) + cnt_flip
                ratio = float(np.abs(area).sum()) / max(rest_areas[sname], 1e-6)
                if ratio < min_area_ratio:
                    min_area_ratio = ratio
        total_inversions += inversions
        w0, _, _ = eval_pose(data, anim_name, 0.0)
        w1, _, _ = eval_pose(data, anim_name, dur)
        if anim_name == 'die':
            end_err = 0.0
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
            f'  {anim_name:12s}: frames={n_steps+1:3d} inv={inversions} neg_scale={neg_cnt} '
            f'min_area={min_area_ratio:.4f} start_err={start_err:.2f}px end_err={end_err:.2f}px'
        )
        assert end_err < 0.05, f'{anim_name} failed continuity check: end_err={end_err:.3f}px'
        assert start_err < 0.05, f'{anim_name} failed start continuity check: start_err={start_err:.3f}px'

    if inv_details:
        print('Inversion breakdown:', inv_details)
    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert total_neg_scales == 0, f'Negative bone scales detected: {total_neg_scales}'
    assert total_inversions == 0, f'Triangle inversions detected: {total_inversions} ({inv_details})'
    print(
        f'MOTION VALIDATION PASS: {total_frames} sampled 60Hz frames, 0 inversions, 0 negative scales, '
        f'{len(data["bones"])} bones, {len(data["slots"])} slots, {len(data["animations"])} animations!'
    )

    # 4. Render 20-pose (4x5) story contact sheet covering ALL 9 clips & dramatic beats!
    shots = [
        ('idle_loop',   0.00, 'idle_loop t=0.00 (grounded rest)'),
        ('idle_loop',   1.46, 'idle_loop t=1.46 (curious twitch)'),
        ('cast',        0.30, 'cast t=0.30 (step + VALVE CRANK!)'),
        ('cast',        0.64, 'cast t=0.64 (RELEASE + RECOIL!)'),

        ('cast',        0.92, 'cast t=0.92 (sustained jet thrust)'),
        ('attack',      0.24, 'attack t=0.24 (low coiled lunge)'),
        ('attack',      0.56, 'attack t=0.56 (HIT HORIZONTAL!)'),
        ('attack',      0.84, 'attack t=0.84 (high arc sweep)'),

        ('flame_burst', 0.46, 'flame_burst t=0.46 (HIT_1!)'),
        ('flame_burst', 0.70, 'flame_burst t=0.70 (dip & pump)'),
        ('flame_burst', 0.94, 'flame_burst t=0.94 (HIT_2 BIG!)'),
        ('power_up',    0.22, 'power_up t=0.22 (pump #1)'),

        ('power_up',    0.46, 'power_up t=0.46 (pump #2 swell)'),
        ('power_up',    0.66, 'power_up t=0.66 (RELEASE TALL!)'),
        ('hurt',        0.11, 'hurt t=0.11 (stagger + foot lift)'),
        ('die',         0.56, 'die t=0.56 (knees buckle)'),

        ('die',         1.22, 'die t=1.22 (collapsed flat y=0)'),
        ('summon',      0.26, 'summon t=0.26 (crouched rise)'),
        ('revive',      0.24, 'revive t=0.24 (push up from kneel)'),
        ('revive',      0.46, 'revive t=0.46 (re-ignite flare)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=560, H=340, scale=0.26, ox=410, oy=304)
        cv2.putText(fr, label, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.50, (255, 238, 192), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (559, 339), (74, 80, 96), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(5)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    print('Saved 20-pose out/preview_sheet.png')

    # 5. Render high-res 4-panel Extreme Seam & Choreography Audit!
    close_shots = [
        ('cast',     0.30, 'CAST VALVE CRANK (0.30s) - step + arm IK', 0.44, 340, 430),
        ('cast',     0.64, 'CAST PEAK (0.64s) - recoil + hose + fire', 0.36, 480, 420),
        ('power_up', 0.66, 'POWER_UP PEAK (0.66s) - tank swell + bow', 0.44, 340, 430),
        ('die',      1.24, 'DIE FLAT (1.24s) - floor collapse y=0',    0.44, 340, 430),
    ]
    ctiles = []
    for aname, ts, label, sc, ox, oy in close_shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=640, H=470, scale=sc, ox=ox, oy=oy)
        cv2.putText(fr, label, (12, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.54, (255, 240, 188), 2, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (639, 469), (86, 92, 110), 1)
        ctiles.append(fr)
    Image.fromarray(np.vstack([np.hstack(ctiles[:2]), np.hstack(ctiles[2:])])).save(OUT_DIR / 'flame_closeup.png')
    print('Saved 4-panel close-up audit out/flame_closeup.png')


if __name__ == '__main__':
    main()
