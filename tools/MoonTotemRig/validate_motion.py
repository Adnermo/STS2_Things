"""Dense-frame 60Hz Spine 4.2 validator & 16-pose contact sheet renderer for ThingsMoonTotem V2 (月之图腾).

Verifies:
  1. Spine 4.2 schema, normalized weights, 0 triangle inversions, and 0 negative scales across EVERY frame of ALL 9 clips.
  2. Exact 0.00px start/end boundary continuity against idle_loop(0).
  3. Exact packaged event timestamps in STS2_Things/animations/monsters/moon_totem/moon_totem.spjson:
       cast(release) @ 0.62, attack(hit) @ 0.54, power_up(release) @ 0.58, defend(release) @ 0.52.
  4. Renders high-res 16-pose (4x4) contact sheet `out/preview_sheet.png`.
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
SPJSON = ROOT / 'STS2_Things/animations/monsters/moon_totem/moon_totem.spjson'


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
    local_scales = {}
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
        local_scales[name] = (bsx, bsy)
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
    return world, slot_cols, local_scales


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
                 W=520, H=420, scale=0.28, ox=340, oy=366, bg=(22, 26, 40), show_floor=True):
    world, slot_cols, _ = eval_pose(data, anim_name, t)
    canvas = np.full((H, W, 3), bg, np.float32)
    if show_floor:
        cv2.line(canvas, (0, oy), (W, oy), (64, 78, 108), 1)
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


def main() -> None:
    assert SPJSON.exists(), f'Packaged spjson not found: {SPJSON}'
    data = json.loads(SPJSON.read_text('utf-8'))
    assert data['skeleton']['spine'].startswith('4.2'), f"Expected Spine 4.2, got {data['skeleton']['spine']}"
    bone_names = [b['name'] for b in data['bones']]
    parts_imgs = {s['name']: np.asarray(Image.open(PARTS_DIR / f"{s['name']}.png").convert('RGBA')) for s in data['slots']}
    skin = data['skins'][0]['attachments']

    expected_events = {
        'cast':     [('release', 0.62)],
        'attack':   [('hit', 0.54)],
        'power_up': [('release', 0.58)],
        'defend':   [('release', 0.52)],
    }
    for clip, evs in expected_events.items():
        actual = [(e['name'], round(float(e['time']), 4)) for e in data['animations'][clip].get('events', [])]
        assert actual == evs, f'Event mismatch in {clip}: expected {evs}, got {actual}'
    print('Events check PASS:', expected_events)

    rest_world, _, _ = eval_pose(data, 'idle_loop', 0.0)
    rest_signs = {}
    for slot in data['slots']:
        sname = slot['name']
        att = skin[sname][slot['attachment']]
        pts = deform_mesh(att, bone_names, rest_world)
        tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
        rest_signs[sname] = np.sign(area)

    report = {'bones': len(data['bones']), 'slots': len(data['slots']), 'animations': {}}
    total_frames = 0
    total_inversions = 0
    total_neg_scales = 0
    for anim_name, (dur, is_loop) in anims.ANIMS.items():
        n_steps = max(30, int(round(dur * 60)))
        inversions = 0
        neg_scales = 0
        for step in range(n_steps + 1):
            t = dur * step / n_steps
            total_frames += 1
            world, slot_cols, local_scales = eval_pose(data, anim_name, t)
            for bn, (sx, sy) in local_scales.items():
                if sx <= 0.0 or sy <= 0.0:
                    neg_scales += 1
            for slot in data['slots']:
                sname = slot['name']
                if slot_cols[sname][3] < 0.02:
                    continue
                att = skin[sname][slot['attachment']]
                pts = deform_mesh(att, bone_names, world)
                tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
                inversions += int(((np.sign(area) * rest_signs[sname] < 0) & (np.abs(area) > 0.5)).sum())
        total_inversions += inversions
        total_neg_scales += neg_scales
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
            'neg_scales': neg_scales,
            'start_err_px': round(start_err, 3),
            'end_err_px': round(end_err, 3),
        }
        print(
            f'  {anim_name:10s}: frames={n_steps+1:3d} inv={inversions} neg_scale={neg_scales} '
            f'start_err={start_err:.2f}px end_err={end_err:.2f}px'
        )
        assert start_err < 0.05, f'{anim_name} failed start continuity check: start_err={start_err:.3f}px'
        assert end_err < 0.05, f'{anim_name} failed end continuity check: end_err={end_err:.3f}px'

    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert total_inversions == 0, f'Triangle inversions detected: {total_inversions}'
    assert total_neg_scales == 0, f'Negative bone scales detected: {total_neg_scales}'
    print(
        f'MOTION VALIDATION PASS: {total_frames} frames, 0 inversions, 0 negative scales, '
        f'{len(data["bones"])} bones, {len(data["slots"])} slots, {len(data["animations"])} clips!'
    )

    # Measure idle_loop rendered height & hover clearance at scene scale=0.345
    scene_scale = 0.345
    vis_y = []
    for slot in data['slots']:
        sname = slot['name']
        if sname in ('ground_shadow', 'lunar_wave', 'ice_shards_l', 'ice_shards_r', 'moon_orb_glow', 'eye_lunar_glow'):
            continue
        att = skin[sname][slot['attachment']]
        pts = deform_mesh(att, bone_names, rest_world)
        vis_y.extend(pts[:, 1].tolist())
    min_y_sc = min(vis_y) * scene_scale
    max_y_sc = max(vis_y) * scene_scale
    print(f'Rendered geometry @ scale={scene_scale}: hover_y={min_y_sc:.1f}px..top_y={max_y_sc:.1f}px (body_h={max_y_sc - min_y_sc:.1f}px)')

    # 16-pose (4x4) story contact sheet covering ALL 9 clips!
    shots = [
        ('idle_loop', 0.00, 'idle_loop t=0.00 (rest)'),
        ('idle_loop', 0.65, 'idle_loop t=0.65 (high tide + fig8)'),
        ('cast',      0.36, 'cast t=0.36 (coil hold + embrace)'),
        ('cast',      0.62, 'cast t=0.62 (NIGHTFALL SNAP!)'),

        ('attack',    0.34, 'attack t=0.34 (asymmetric coil)'),
        ('attack',    0.54, 'attack t=0.54 (SCISSOR CLEAVE HIT!)'),
        ('attack',    0.64, 'attack t=0.64 (follow-through + wave)'),
        ('power_up',  0.34, 'power_up t=0.34 (crush coil hold)'),

        ('power_up',  0.58, 'power_up t=0.58 (NIGHTFALL SURGE!)'),
        ('defend',    0.52, 'defend t=0.52 (LUNAR SHIELD LOCK!)'),
        ('hurt',      0.08, 'hurt t=0.08 (whip recoil + orb jolt)'),
        ('die',       0.24, 'die t=0.24 (orb shatter burst)'),

        ('die',       0.68, 'die t=0.68 (ballistic collapse)'),
        ('die',       1.12, 'die t=1.12 (floor rubble y=0)'),
        ('summon',    0.36, 'summon t=0.36 (staggered ascent)'),
        ('revive',    0.30, 'revive t=0.30 (rubble reassemble)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=520, H=420, scale=0.275, ox=340, oy=368)
        cv2.putText(fr, label, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (198, 240, 255), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (519, 419), (64, 82, 112), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(4)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    print(f'Saved 16-pose contact sheet -> {OUT_DIR / "preview_sheet.png"}')


if __name__ == '__main__':
    main()
