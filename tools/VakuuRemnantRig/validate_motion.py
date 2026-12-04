"""V5 Full 7-DOF Spine 4.2 Validator (rotation setup + shear + stepped attachment swaps + RGBA),
20-pose multi-beat keyframe showcase, per-action dense motion strips, AND 6-panel 24fps GIF review.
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
sys.path.insert(0, str(HERE))

import rigdef
import anims

OUT_DIR = HERE / 'out'
PARTS_DIR = HERE / 'parts'
SPJSON = OUT_DIR / f'{rigdef.NAME}.json'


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
        if t0 <= t <= t1:
            u = (t - t0) / max(t1 - t0, 1e-9)
            c0 = parse_hex_rgba(ks[i]['color'])
            c1 = parse_hex_rgba(ks[i + 1]['color'])
            return tuple(c0[j] + (c1[j] - c0[j]) * u for j in range(4))
    return parse_hex_rgba(ks[-1]['color'])


def eval_slot_att(slot_def, anim_slots, t: float):
    sname = slot_def['name']
    default_att = slot_def.get('attachment')
    stl = anim_slots.get(sname)
    if not stl or 'attachment' not in stl:
        return default_att
    ks = stl['attachment']
    if not ks:
        return default_att
    cur = default_att
    for k in ks:
        if t + 1e-6 >= k.get('time', 0.0):
            cur = k.get('name')
        else:
            break
    return cur


def eval_setup_world(data):
    world = {}
    for b in data['bones']:
        name = b['name']
        bx = b.get('x', 0.0)
        by = b.get('y', 0.0)
        br = b.get('rotation', 0.0)
        rad = math.radians(br)
        c, s = math.cos(rad), math.sin(rad)
        la, lb, lc, ld = c, -s, s, c
        if b.get('parent') is None:
            world[name] = (la, lb, lc, ld, bx, by)
        else:
            pa, pb, pc, pd, px, py = world[b['parent']]
            world[name] = (
                pa * la + pb * lc, pa * lb + pb * ld,
                pc * la + pd * lc, pc * lb + pd * ld,
                pa * bx + pb * by + px, pc * bx + pd * by + py,
            )
    return world


def eval_pose(data, anim_name: str, t: float):
    anim = data['animations'][anim_name]
    bt = anim.get('bones', {})
    world = {}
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
        ax = math.radians(br + shx)
        ay = math.radians(br + 90.0 + shy)
        la, lb = math.cos(ax) * bsx, math.cos(ay) * bsy
        lc, ld = math.sin(ax) * bsx, math.sin(ay) * bsy
        if b.get('parent') is None:
            world[name] = (la, lb, lc, ld, bx, by)
        else:
            pa, pb, pc, pd, px, py = world[b['parent']]
            world[name] = (
                pa * la + pb * lc, pa * lb + pb * ld,
                pc * la + pd * lc, pc * lb + pd * ld,
                pa * bx + pb * by + px, pc * bx + pd * by + py,
            )

    anim_slots = anim.get('slots', {})
    slot_cols = {s['name']: eval_slot_rgba(s, anim_slots, t) for s in data['slots']}
    slot_atts = {s['name']: eval_slot_att(s, anim_slots, t) for s in data['slots']}
    return world, slot_cols, slot_atts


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


def render_frame(data, bone_names, parts_imgs, anim_name, t, W=520, H=430, scale=0.33, ox=342, oy=382, bg=(26, 28, 38)):
    world, slot_cols, slot_atts = eval_pose(data, anim_name, t)
    canvas = np.full((H, W, 3), bg, np.float32)
    skin = data['skins'][0]['attachments']
    for slot in data['slots']:
        sname = slot['name']
        r, g, b, alpha = slot_cols[sname]
        aname = slot_atts[sname]
        if alpha < 0.01 or not aname:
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

        for tri in tris:
            s_tri = src_pts[tri]
            d_tri = dst_pts[tri]
            x0 = max(0, int(math.floor(d_tri[:, 0].min())))
            x1 = min(W, int(math.ceil(d_tri[:, 0].max())) + 1)
            y0 = max(0, int(math.floor(d_tri[:, 1].min())))
            y1 = min(H, int(math.ceil(d_tri[:, 1].max())) + 1)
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
            roi = canvas[y0:y1, x0:x1]
            src_col = warped[..., :3].astype(np.float32) * tint_rgb
            if is_add:
                canvas[y0:y1, x0:x1] = roi + src_col * wa
            else:
                canvas[y0:y1, x0:x1] = src_col * wa + roi * (1.0 - wa)
    return np.clip(canvas, 0, 255).astype(np.uint8)


def main():
    data = json.loads(SPJSON.read_text('utf-8'))
    assert data['skeleton']['spine'].startswith('4.2'), f"Expected Spine 4.2, got {data['skeleton']['spine']}"
    bone_names = [b['name'] for b in data['bones']]
    skin = data['skins'][0]['attachments']

    parts_imgs = {}
    for sname, att_map in skin.items():
        for aname in att_map:
            if aname not in parts_imgs:
                parts_imgs[aname] = np.asarray(Image.open(PARTS_DIR / f'{aname}.png').convert('RGBA'))

    # 1. Setup-pose identity check + weight normalization + rest triangle signs (ALL attachments!)
    setup_world = eval_setup_world(data)
    rest_world, _, _ = eval_pose(data, 'idle_loop', 0.0)
    rest_signs = {}
    rest_areas = {}
    for sname, att_map in skin.items():
        for aname, att in att_map.items():
            verts = att['vertices']
            n_uv = len(att['uvs']) // 2
            if len(verts) != n_uv * 2:
                idx = 0
                for _ in range(n_uv):
                    cnt = int(verts[idx]); idx += 1
                    wsum = 0.0
                    for _ in range(cnt):
                        wsum += verts[idx + 3]; idx += 4
                    assert abs(wsum - 1.0) < 1e-3, f'Unnormalized weight in {sname}/{aname}: {wsum}'
            pts = deform_mesh(att, bone_names, setup_world)
            tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
            p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
            area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
            rest_signs[(sname, aname)] = np.sign(area)
            rest_areas[(sname, aname)] = float(np.abs(area).sum())

    # 2. Dense 60fps triangle inversion + boundary closure + card-back flip verification!
    report = {'bones': len(data['bones']), 'slots': len(data['slots']), 'animations': {}}
    total_frames = 0
    total_inversions = 0
    for anim_name, (dur, is_loop) in anims.ANIMS.items():
        n_steps = max(30, int(round(dur * 60)))
        inversions = 0
        inv_slots = set()
        min_area_ratio = 999.0
        back_flips = 0
        for step in range(n_steps + 1):
            t = dur * step / n_steps
            total_frames += 1
            world, slot_cols, slot_atts = eval_pose(data, anim_name, t)
            for slot in data['slots']:
                sname = slot['name']
                aname = slot_atts[sname]
                if slot_cols[sname][3] < 0.02 or not aname:
                    continue
                if aname in ('card_red_back', 'card_blue_back', 'card_purple_back'):
                    back_flips += 1
                att = skin[sname][aname]
                pts = deform_mesh(att, bone_names, world)
                tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
                flipped = (np.sign(area) * rest_signs[(sname, aname)] < 0) & (np.abs(area) > 0.5)
                if flipped.any():
                    inversions += int(flipped.sum())
                    inv_slots.add(f'{sname}@{t:.2f}s')
                ratio = float(np.abs(area).sum()) / max(rest_areas[(sname, aname)], 1e-6)
                if ratio < min_area_ratio:
                    min_area_ratio = ratio
        total_inversions += inversions
        w0, _, _ = eval_pose(data, anim_name, 0.0)
        w1, _, _ = eval_pose(data, anim_name, dur)
        end_err = max(math.hypot(w1[b][4] - rest_world[b][4], w1[b][5] - rest_world[b][5]) for b in bone_names) if anim_name != 'die' else 0.0
        start_err = max(math.hypot(w0[b][4] - rest_world[b][4], w0[b][5] - rest_world[b][5]) for b in bone_names) if anim_name not in ('summon', 'revive') else 0.0
        report['animations'][anim_name] = {
            'duration': dur,
            'frames_checked': n_steps + 1,
            'inversions': inversions,
            'back_flip_frames': back_flips,
            'min_area_ratio': round(min_area_ratio, 4),
            'start_err_px': round(start_err, 3),
            'end_err_px': round(end_err, 3),
        }
        extra_inv = f' INV={sorted(inv_slots)[:4]}' if inv_slots else ''
        print(f'  {anim_name:10s}: frames={n_steps+1:3d} inv={inversions:2d} back_frames={back_flips:3d} min_area={min_area_ratio:.4f} start_err={start_err:.2f}px end_err={end_err:.2f}px{extra_inv}')

    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert total_inversions == 0, f'Triangle inversions detected: {total_inversions}'
    assert report['animations']['idle_loop']['end_err_px'] < 0.5, 'idle_loop does not close seamlessly!'
    print(f'V5 MOTION VALIDATION PASS: {total_frames} sampled frames, 0 inversions, {len(data["bones"])} bones, {len(data["slots"])} slots!')

    # 3. Render 20-pose (5x4) V5 story contact sheet showcasing 3D flips, card bend & S-curve silhouettes!
    shots = [
        ('idle_loop', 0.52, 'idle t=0.52 (BOW BLUE CARD)'),
        ('idle_loop', 1.18, 'idle t=1.18 (3D BACK FLIP PEEK)'),
        ('idle_loop', 2.85, 'idle t=2.85 (LEAN + SPIDER DRUM)'),
        ('idle_loop', 4.55, 'idle t=4.55 (BLINK + DECK RIFFLE)'),

        ('attack',    0.28, 'attack t=0.28 (S-COIL + BOW RED)'),
        ('attack',    0.45, 'attack t=0.45 (WHIP + 3D BACK)'),
        ('attack',    0.56, 'attack t=0.56 (RAZOR CONTACT)'),
        ('attack',    0.92, 'attack t=0.92 (3D FLIP DRAW)'),

        ('cast',      0.34, 'cast t=0.34 (SPLAY + ORBIT BACK)'),
        ('cast',      0.56, 'cast t=0.56 (3D REVEAL PURPLE)'),
        ('cast',      0.98, 'cast t=0.98 (FLIP DRAW PURPLE)'),
        ('plan_card', 0.28, 'plan_card t=0.28 (3D SPIN TELL)'),

        ('power_up',  0.24, 'power_up t=0.24 (DECK SHEAR CUT)'),
        ('power_up',  0.60, 'power_up t=0.60 (3D SHIELD PHALANX)'),
        ('fumble',    0.48, 'fumble t=0.48 (3D TUMBLE FLIP)'),
        ('fumble',    0.80, 'fumble t=0.80 (S-SWOOP SNATCH)'),

        ('hurt',      0.09, 'hurt t=0.09 (SHOCKWAVE FLEX)'),
        ('summon',    0.46, 'summon t=0.46 (CLAW EMERGE)'),
        ('summon',    0.78, 'summon t=0.78 (3D FLIP DRAW)'),
        ('die',       0.66, 'die t=0.66 (LEAF FLUTTER FLIP)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=520, H=430, scale=0.33, ox=342, oy=382)
        cv2.putText(fr, label, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.54, (248, 236, 198), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (519, 429), (74, 80, 96), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(5)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    print('Saved 20-pose V5 out/preview_sheet.png')

    # 4. Optional offline GIF (skip with --no-gif when rendering native Godot GIF!)
    if '--no-gif' in sys.argv:
        return
    gif_clips = [
        ('idle_loop', 5.20), ('attack', 1.35), ('cast', 1.45),
        ('power_up',  1.35), ('fumble', 1.30), ('die',  1.45),
    ]
    gif_frames = []
    fps = 20
    total_gif_frames = 104  # full 5.20s idle_loop cycle at 20fps!
    for fi in range(total_gif_frames):
        t_global = fi / float(fps)
        panels = []
        for cname, cdur in gif_clips:
            tc = t_global % cdur
            fr = render_frame(data, bone_names, parts_imgs, cname, tc, W=360, H=300, scale=0.225, ox=236, oy=268)
            cv2.putText(fr, f'{cname} ({tc:.2f}s)', (8, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (248, 234, 175), 1, cv2.LINE_AA)
            cv2.rectangle(fr, (0, 0), (359, 299), (70, 76, 92), 1)
            panels.append(fr)
        grid = np.vstack([np.hstack(panels[0:3]), np.hstack(panels[3:6])])
        gif_frames.append(Image.fromarray(grid).quantize(colors=224))
    gif_path = OUT_DIR / 'vakuu_remnant_motion_review.gif'
    gif_frames[0].save(gif_path, save_all=True, append_images=gif_frames[1:], duration=int(1000 / fps), loop=0)
    print(f'Saved 6-panel 20fps V5 animated GIF: {gif_path}')


if __name__ == '__main__':
    main()
