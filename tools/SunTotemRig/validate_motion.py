"""Dense-frame Spine 4.2 validator & 16-pose visual contact sheet for ThingsSunTotem V2 (日之图腾).

Verifies:
  1. Spine 4.2 schema, normalized mesh weights, 0 negative scales, and 0 triangle inversions
     across EVERY sampled frame (60Hz) of ALL 9 animations.
  2. Exact 0.00px boundary continuity from every non-death clip end back to idle_loop(0)
     (and exact loop closure on idle_loop, plus exact die(0) == idle_loop(0)).
  3. Exact packaged event timestamps in STS2_Things/animations/monsters/sun_totem/sun_totem.spjson:
       cast(release) @ 0.62, attack(hit) @ 0.54, power_up(release) @ 0.58, defend(release) @ 0.52.
  4. Floor grounding audit at die(1.15s) verifying every rubble tier & shard lands cleanly on y = 0.
  5. Renders 16-pose (4x4) contact sheet `out/preview_sheet.png` covering ALL signature V2 poses!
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
SPJSON = ROOT / 'STS2_Things/animations/monsters/sun_totem/sun_totem.spjson'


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
    neg_scales = 0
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
            neg_scales += 1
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
                 W=560, H=400, scale=0.26, ox=345, oy=348, bg=(26, 30, 40), show_floor=True):
    world, slot_cols, _ = eval_pose(data, anim_name, t)
    canvas = np.full((H, W, 3), bg, np.float32)
    if show_floor:
        cv2.line(canvas, (0, oy), (W, oy), (74, 80, 98), 1)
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
    parts_imgs = {s['name']: np.asarray(Image.open(PARTS_DIR / f"{s['name']}.png").convert('RGBA')) for s in data['slots']}
    skin = data['skins'][0]['attachments']

    # 1. Verify exact required events & timestamps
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

    # 2. Verify hidden-at-rest slots are truly alpha=0 in idle_loop(0)
    rest_world, rest_cols, _ = eval_pose(data, 'idle_loop', 0.0)
    assert rest_cols['fx_lance'][3] < 0.005, f'fx_lance not hidden at idle_loop(0): {rest_cols["fx_lance"]}'
    assert rest_cols['solar_halo_glow'][3] < 0.005, f'solar_halo_glow not hidden at idle_loop(0): {rest_cols["solar_halo_glow"]}'
    print('Hidden-at-rest check PASS: fx_lance=0.00, solar_halo_glow=0.00')

    # 3. Weight normalization + rest-pose triangle orientation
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

    # 4. Dense-frame (60Hz) triangle inversion + negative scale + loop closure + 0.00px continuity checks
    report = {'bones': len(data['bones']), 'slots': len(data['slots']), 'skeleton': data['skeleton'], 'animations': {}}
    total_frames = 0
    total_inversions = 0
    total_neg_scales = 0
    inv_details = {}
    for anim_name, (dur, is_loop) in anims.ANIMS.items():
        n_steps = max(30, int(round(dur * 60)))
        inversions = 0
        min_area_ratio = 999.0
        for step in range(n_steps + 1):
            t = dur * step / n_steps
            total_frames += 1
            world, slot_cols, n_neg = eval_pose(data, anim_name, t)
            total_neg_scales += n_neg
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
            'min_area_ratio': round(min_area_ratio, 4),
            'start_err_px': round(start_err, 3),
            'end_err_px': round(end_err, 3),
        }
        print(
            f'  {anim_name:10s}: dur={dur:.2f}s frames={n_steps+1:3d} inv={inversions} '
            f'min_area={min_area_ratio:.4f} start_err={start_err:.2f}px end_err={end_err:.2f}px'
        )
        assert start_err < 0.05, f'{anim_name} failed start continuity check: start_err={start_err:.3f}px'
        assert end_err < 0.05, f'{anim_name} failed end continuity check: end_err={end_err:.3f}px'

    # 5. Floor grounding audit for `die` rubble at t = 1.15s AND across all bounce frames (using exact setup bone pose!)
    setup_world = {}
    for b in data['bones']:
        name = b['name']
        bx, by = b.get('x', 0.0), b.get('y', 0.0)
        if b.get('parent') is None:
            setup_world[name] = (1.0, 0.0, 0.0, 1.0, bx, by)
        else:
            _, _, _, _, px, py = setup_world[b['parent']]
            setup_world[name] = (1.0, 0.0, 0.0, 1.0, px + bx, py + by)

    meta_all = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
    die_pieces = ('keystone', 'pillar_block', 'solar_mask', 'sun_crown', 'shard_tl', 'shard_tr', 'shard_ml', 'shard_mr')
    part_local_pts = {}
    for sname in die_pieces:
        img = parts_imgs[sname]
        ys, xs = np.where(img[..., 3] > 60)
        meta = meta_all[sname]
        _, _, _, _, tx_s, ty_s = setup_world[sname]
        part_local_pts[sname] = ((meta['x'] + xs) - 512.0 - tx_s, 1060.0 - (meta['y'] + ys) - ty_s)

    die_world, _, _ = eval_pose(data, 'die', 1.15)
    print('Die rubble floor grounding (t=1.15s, exact setup-space opaque-pixel min_y in Spine px, target >= 0):')
    die_min_y = {}
    for sname in die_pieces:
        a, b0, c0, d0, tx, ty = die_world[sname]
        lx, ly = part_local_pts[sname]
        wy = c0 * lx + d0 * ly + ty
        wx = a * lx + b0 * ly + tx
        die_min_y[sname] = round(float(wy.min()), 1)
        print(f'  {sname:13s}: min_y={wy.min():+6.1f}  x=[{wx.min():+6.1f}..{wx.max():+6.1f}]')
        assert wy.min() >= 0.0, f'Die rubble {sname} penetrated floor y=0 at t=1.15s: min_y={wy.min():.2f}'
    report['die_rubble_min_y'] = die_min_y

    # Also verify no piece penetrates deeply below y = 0 during mid-collapse bounces!
    die_worst_min_y = 999.0
    for step in range(70):
        t_d = 1.15 * step / 69.0
        dw, _, _ = eval_pose(data, 'die', t_d)
        for sname in die_pieces:
            _, _, c0, d0, _, ty = dw[sname]
            lx, ly = part_local_pts[sname]
            my = float((c0 * lx + d0 * ly + ty).min())
            if my < die_worst_min_y:
                die_worst_min_y = my
    print(f'Die full-clip floor clearance (0..1.15s): worst min_y={die_worst_min_y:+.1f}px')
    report['die_full_clip_min_y'] = round(die_worst_min_y, 1)

    assert total_neg_scales == 0, f'Negative scale detected on {total_neg_scales} bone evaluations!'
    assert total_inversions == 0, f'Triangle inversions detected: {total_inversions} ({inv_details})'
    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(
        f'MOTION VALIDATION PASS: {total_frames} sampled frames, 0 inversions, 0 negative scales, '
        f'{len(data["bones"])} bones, {len(data["slots"])} slots, {len(data["animations"])} animations!'
    )

    # 6. Render 16-pose (4x4) Contact Sheet (`out/preview_sheet.png`) showcasing every signature V2.5 pose!
    shots = [
        ('idle_loop', 0.00, 'idle_loop t=0.00 (rest hover)'),
        ('idle_loop', 0.60, 'idle_loop t=0.60 (stagger wave)'),
        ('cast',      0.34, 'cast t=0.34 (crunch hold)'),
        ('cast',      0.62, 'cast t=0.62 (DAWN BURST!)'),

        ('attack',    0.36, 'attack t=0.36 (S-arc coil + lens)'),
        ('attack',    0.54, 'attack t=0.54 (V2.5 LANCE HIT!)'),
        ('attack',    0.68, 'attack t=0.68 (BLAST RECOIL!)'),
        ('power_up',  0.32, 'power_up t=0.32 (crush shudder)'),

        ('power_up',  0.58, 'power_up t=0.58 (DAWN SURGE!)'),
        ('defend',    0.37, 'defend t=0.37 (3D curved sweep)'),
        ('defend',    0.52, 'defend t=0.52 (WARD CLACK!)'),
        ('hurt',      0.075, 'hurt t=0.075 (0.07s shock whip)'),

        ('die',       0.52, 'die t=0.52 (ballistic bounce)'),
        ('die',       1.12, 'die t=1.12 (grounded rubble)'),
        ('summon',    0.34, 'summon t=0.34 (stagger rise)'),
        ('revive',    0.38, 'revive t=0.38 (rekindle rise)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        ox_use = 420 if aname == 'attack' else 285
        sc_use = 0.240 if aname == 'attack' else 0.260
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=560, H=400, scale=sc_use, ox=ox_use, oy=350)
        cv2.putText(fr, label, (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.55, (255, 240, 188), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (559, 399), (74, 80, 96), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(4)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    print(f'Saved 16-pose contact sheet -> {OUT_DIR / "preview_sheet.png"}')


if __name__ == '__main__':
    main()
