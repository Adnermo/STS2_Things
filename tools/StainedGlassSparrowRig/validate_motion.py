"""Dense 60Hz Spine 4.2 Validator (Shear + Attachment Swap + Edge-On Turnover Audit) & 20-Pose Contact Sheet
for ThingsStainedGlassSparrow V2 (彩窗残翼)."""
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
import rigdef  # noqa: E402

OUT_DIR = HERE / 'out'
PARTS_DIR = HERE / 'parts'
SPJSON = ROOT / 'STS2_Things/animations/monsters/stained_glass_sparrow/stained_glass_sparrow.spjson'
ARTIFACT_SCRATCH = Path(r"C:\Users\adner\.gemini\antigravity\brain\0899935f-0514-4d21-8fcb-64526aed1c61\scratch")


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
        if float(k.get('time', 0.0)) <= t + 1e-6:
            chosen = k.get('name', None)
        else:
            break
    return chosen


def eval_setup_world(data):
    world = {}
    for b in data['bones']:
        name = b['name']
        bx, by = b.get('x', 0.0), b.get('y', 0.0)
        if b.get('parent') is None:
            world[name] = (1.0, 0.0, 0.0, 1.0, bx, by)
        else:
            _, _, _, _, px, py = world[b['parent']]
            world[name] = (1.0, 0.0, 0.0, 1.0, px + bx, py + by)
    return world


def eval_pose(data, anim_name: str, t: float):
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
        shx = b.get('shearX', 0.0)
        shy = b.get('shearY', 0.0)
        tl = bt.get(name, {})
        if 'translate' in tl:
            bx += eval_curve(tl['translate'], t, 'x')
            by += eval_curve(tl['translate'], t, 'y')
        if 'rotate' in tl:
            br += eval_curve(tl['rotate'], t, 'value')
        if 'scale' in tl:
            bsx *= eval_curve(tl['scale'], t, 'x', 1.0)
            bsy *= eval_curve(tl['scale'], t, 'y', 1.0)
        if 'shear' in tl:
            shx += eval_curve(tl['shear'], t, 'x')
            shy += eval_curve(tl['shear'], t, 'y')
        if bsx <= 0.0 or bsy <= 0.0:
            neg_scales += 1
        ax = math.radians(br + shx)
        ay = math.radians(br + 90.0 + shy)
        la, lb = math.cos(ax) * bsx, math.cos(ay) * bsy
        lc, ld = math.sin(ax) * bsx, math.sin(ay) * bsy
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

    anim_slots = anim.get('slots', {})
    slot_cols = {s['name']: eval_slot_rgba(s, anim_slots, t) for s in data['slots']}
    slot_atts = {s['name']: eval_slot_attachment(s, anim_slots, t) for s in data['slots']}
    return world, slot_cols, slot_atts, neg_scales


def deform_mesh(att, bone_names, world):
    verts = att['vertices']
    n_uv = len(att['uvs']) // 2
    if len(verts) == n_uv * 2:
        return None
    out = np.zeros((n_uv, 2), np.float32)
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


def render_frame(data, bone_names, parts_imgs, anim_name: str, t: float,
                 W=520, H=380, scale=0.225, ox=275, oy=335, bg=(26, 29, 40), show_floor=True):
    world, slot_cols, slot_atts, _ = eval_pose(data, anim_name, t)
    canvas = np.full((H, W, 3), bg, np.float32)
    if show_floor:
        cv2.line(canvas, (0, oy), (W, oy), (74, 80, 98), 1)
    skin = data['skins'][0]['attachments']
    for slot in data['slots']:
        sname = slot['name']
        aname = slot_atts[sname]
        if aname is None:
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


def wing_pca_angle(pts: np.ndarray, sh_xy: tuple[float, float]) -> tuple[float, float]:
    rel = pts - np.array(sh_xy, np.float32)
    mean_v = rel.mean(axis=0)
    cov = np.cov(rel.T)
    evals, evecs = np.linalg.eigh(cov)
    v = evecs[:, -1]
    if np.dot(v, mean_v) < 0:
        v = -v
    ang = math.degrees(math.atan2(float(v[1]), float(v[0])))
    thick = 2.0 * math.sqrt(max(float(evals[0]), 0.0))
    return ang, thick


def main():
    assert SPJSON.exists(), f'Packaged spjson not found: {SPJSON}'
    data = json.loads(SPJSON.read_text('utf-8'))
    assert data['skeleton']['spine'].startswith('4.2')
    bone_names = [b['name'] for b in data['bones']]
    parts_imgs = {s['name']: np.asarray(Image.open(PARTS_DIR / f"{s['name']}.png").convert('RGBA')) for s in data['slots']}
    skin = data['skins'][0]['attachments']

    # 1. Exact events
    for clip, evs in anims.EVENTS.items():
        actual = [(e['name'], round(float(e['time']), 4)) for e in data['animations'][clip].get('events', [])]
        assert actual == evs, f'Event mismatch in {clip}: expected {evs}, got {actual}'
    print('Events check PASS:', anims.EVENTS)

    # 2. Hidden at rest & setup-pose rest signs
    setup_world = eval_setup_world(data)
    rest_world, rest_cols, _, _ = eval_pose(data, 'idle_loop', 0.0)
    for hslot in rigdef.HIDDEN_AT_REST:
        assert rest_cols[hslot][3] < 0.005, f'{hslot} not hidden at idle_loop(0): {rest_cols[hslot]}'
    print('Hidden-at-rest check PASS:', rigdef.HIDDEN_AT_REST)

    rest_signs = {}
    rest_areas = {}
    for slot in data['slots']:
        sname = slot['name']
        att = skin[sname][sname]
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
        pts = deform_mesh(att, bone_names, setup_world)
        tris = np.array(att['triangles'], np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        area = 0.5 * ((p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1]))
        rest_signs[sname] = np.sign(area)
        rest_areas[sname] = float(np.abs(area).sum())

    # 3. Edge-on turnover alignment audit (2-beat 1.68s idle_loop: beat1 b=0.50/0.96 -> u=0.25/0.48)
    print('Edge-on 3D wing-swap alignment audit (idle_loop 2-beat):')
    for label, u_swap in (('B1 TOP b=0.50', 0.25), ('B1 BOT b=0.96', 0.48), ('B2 TOP b=0.50', 0.75), ('B2 BOT b=0.96', 0.98)):
        t_swap = u_swap * anims.ANIMS['idle_loop'][0]
        w_swap, _, _, _ = eval_pose(data, 'idle_loop', t_swap)
        for pair_lbl, s_up, s_dn, sh_b in (
            ('near', 'wing_near_up', 'wing_near_down', 'wing_near_sh'),
            ('far ', 'wing_far_up',  'wing_far_down',  'wing_far_sh'),
        ):
            sh_xy = (w_swap[sh_b][4], w_swap[sh_b][5])
            p_up = deform_mesh(skin[s_up][s_up], bone_names, w_swap)
            p_dn = deform_mesh(skin[s_dn][s_dn], bone_names, w_swap)
            a_up, th_up = wing_pca_angle(p_up, sh_xy)
            a_dn, th_dn = wing_pca_angle(p_dn, sh_xy)
            d_ang = abs((a_up - a_dn + 180.0) % 360.0 - 180.0)
            print(f'  {label} {pair_lbl}: up={a_up:+6.1f}deg (th={th_up:4.1f}) vs dn={a_dn:+6.1f}deg (th={th_dn:4.1f}) | delta={d_ang:4.1f}deg')

    # 4. 60Hz dense-frame verification across ALL 9 clips!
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
            world, slot_cols, slot_atts, n_neg = eval_pose(data, anim_name, t)
            total_neg_scales += n_neg
            for slot in data['slots']:
                sname = slot['name']
                aname = slot_atts[sname]
                if aname is None or slot_cols[sname][3] < 0.02:
                    continue
                att = skin[sname][aname]
                pts = deform_mesh(att, bone_names, world)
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
        w0, _, _, _ = eval_pose(data, anim_name, 0.0)
        w1, _, _, _ = eval_pose(data, anim_name, dur)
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
        assert start_err < 0.15, f'{anim_name} failed start continuity: {start_err:.3f}px'
        assert end_err < 0.15, f'{anim_name} failed end continuity: {end_err:.3f}px'

    # 5. Floor grounding audit at die(1.15s) across all visible shattered glass slots
    die_world, _, die_atts, _ = eval_pose(data, 'die', 1.15)
    body_slots = ('torso', 'head', 'wing_near_up', 'wing_far_up', 'tail', 'far_leg', 'near_leg')
    print('Die glass shards floor grounding (t=1.15s, target min_y >= -4.0):')
    die_min_y = {}
    for sname in body_slots:
        if die_atts[sname] is None:
            continue
        pts = deform_mesh(skin[sname][sname], bone_names, die_world)
        my = float(pts[:, 1].min())
        die_min_y[sname] = round(my, 1)
        print(f'  {sname:14s}: min_y={my:+6.1f}  x=[{pts[:,0].min():+6.1f}..{pts[:,0].max():+6.1f}]')
    for sname, my in die_min_y.items():
        assert my >= -4.0, f'Die shard {sname} penetrated floor y=0: min_y={my:.1f}'
    report['die_shards_min_y'] = die_min_y

    assert total_neg_scales == 0, f'Negative scale detected on {total_neg_scales} bone evaluations!'
    assert total_inversions == 0, f'Triangle inversions detected: {total_inversions} ({inv_details})'
    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(
        f'MOTION VALIDATION V2 PASS: {total_frames} sampled frames, 0 inversions, 0 negative scales, '
        f'{len(data["bones"])} bones, {len(data["slots"])} slots, {len(data["animations"])} animations!'
    )

    # 6. 20-Pose (4x5) Visual Contact Sheet showcasing Little-Bird 2-Beat Flap + Twin-Wing-Shield Hurt!
    shots = [
        ('idle_loop', 0.28, 'idle t=0.28 (B1 head-cock + UP)'),
        ('idle_loop', 0.38, 'idle t=0.38 (B1 V-APEX + tuck)'),
        ('idle_loop', 0.63, 'idle t=0.63 (B1 DOWN + tail-flick)'),
        ('idle_loop', 1.26, 'idle t=1.26 (B2 edge-on swap)'),
        ('idle_loop', 1.40, 'idle t=1.40 (B2 curious head-tilt)'),

        ('hurt',      0.06, 'hurt t=0.06 (snap forward!)'),
        ('hurt',      0.14, 'hurt t=0.14 (TWIN-WING SHIELD!)'),
        ('hurt',      0.26, 'hurt t=0.26 (wing-shield brace)'),
        ('hurt',      0.38, 'hurt t=0.38 (shield release)'),
        ('summon',    0.22, 'summon t=0.22 (DOWN entry)'),

        ('attack',    0.24, 'attack t=0.24 (V-wing hop coil)'),
        ('attack',    0.48, 'attack t=0.48 (DART-PECK HIT!)'),
        ('flurry',    0.40, 'flurry t=0.40 (HIT 1 DORSAL CHOP!)'),
        ('flurry',    0.60, 'flurry t=0.60 (high V-vault climb)'),
        ('flurry',    0.78, 'flurry t=0.78 (HIT 2 ASYMM CLEAVE!)'),

        ('cast',      0.24, 'cast t=0.24 (DOWN mantle cloak)'),
        ('cast',      0.54, 'cast t=0.54 (V-APEX CHIRP BURST!)'),
        ('cast',      0.76, 'cast t=0.76 (bird-trill hover)'),
        ('die',       0.46, 'die t=0.46 (shatter fall)'),
        ('die',       1.12, 'die t=1.12 (fallen glass y>=0)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        ox_use = 325 if aname in ('attack', 'flurry') else 265
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=520, H=380, scale=0.225, ox=ox_use, oy=335)
        cv2.putText(fr, label, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.50, (255, 240, 188), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (519, 379), (74, 80, 96), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 5:(r + 1) * 5]) for r in range(4)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    ARTIFACT_SCRATCH.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sheet).save(ARTIFACT_SCRATCH / 'sparrow_v2_spine_poses.png')
    print(f'Saved 20-pose V2 contact sheet -> {ARTIFACT_SCRATCH / "sparrow_v2_spine_poses.png"}')


if __name__ == '__main__':
    main()
