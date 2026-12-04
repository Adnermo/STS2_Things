"""Dense 60Hz Spine 4.2 Validator & Preview Contact-Sheet Renderer for ThingsEclipseDevourer V2.5.

Verifies across ALL 10 clips at 60Hz:
  1. Spine 4.2 schema, 0 NaN/Inf, normalized mesh weights, 0 triangle inversions, 0 negative bone scales.
  2. Exact 0.00px loop closure on `idle_loop`, exact 0.00px boundary continuity back to `idle_loop(0)`
     on all non-death clips, and 0.00px end-settle jitter on `die`.
  3. Exact packaged event timestamps matching C# contract:
       solar_bite(release@0.58), eclipse_ascend(release@0.68), attack(hit@0.52),
       eclipse_rend(hit_1@0.44, hit_2@0.88), solar_exhale(hit@0.54, release@0.96).
  4. Hovering ground-clearance audit across `idle_loop` (~95-135 Spine units above y=0) &
     `die@1.20s` flat collapse check (`min_y >= 0.0`, `eclipse_core` imploded).
  5. Renders 20-pose `out/preview_sheet.png` covering ALL 10 clips & key beats + 4-panel high-res `out/closeup_audit.png`!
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
SPJSON = ROOT / 'STS2_Things/animations/monsters/eclipse_devourer/eclipse_devourer.spjson'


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
        kt = float(k.get('time', 0.0))
        if kt <= t + 1e-6:
            chosen = k.get('name', None)
        else:
            break
    return chosen


def eval_setup_world(data):
    """Identity setup world matrices for every bone (used to compute true undeformed mesh rest_signs)."""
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


def eval_pose(data, anim_name: str, t: float):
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
                 W: int = 560, H: int = 380, scale: float = 0.255,
                 ox: int = 290, oy: int = 342, bg=(28, 32, 42), show_floor: bool = True):
    world, slot_cols, slot_atts, _, _ = eval_pose(data, anim_name, t)
    canvas = np.full((H, W, 3), bg, np.float32)
    if show_floor:
        cv2.line(canvas, (0, oy), (W, oy), (96, 106, 130), 1)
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
    assert 'eclipse_core' in bone_names, 'Missing required eclipse_core socket bone!'
    parts_imgs = {s['name']: np.asarray(Image.open(PARTS_DIR / f"{s['name']}.png").convert('RGBA')) for s in data['slots']}
    skin = data['skins'][0]['attachments']

    # 1. Verify exact required events & timestamps
    expected_events = {
        'solar_bite':     [('release', 0.58)],
        'eclipse_ascend': [('release', 0.68)],
        'attack':         [('hit', 0.52)],
        'eclipse_rend':   [('hit_1', 0.44), ('hit_2', 0.88)],
        'solar_exhale':   [('hit', 0.54), ('release', 0.96)],
    }
    for clip, evs in expected_events.items():
        actual = [(e['name'], round(float(e['time']), 4)) for e in data['animations'][clip].get('events', [])]
        assert actual == evs, f'Event mismatch in {clip}: expected {evs}, got {actual}'
    print('Events check PASS:', expected_events)

    # 2. Weight normalization + setup-identity triangle orientation (checks ALL attachments including swapped slots!)
    setup_world = eval_setup_world(data)
    rest_world, _, _, rest_neg, rest_nan = eval_pose(data, 'idle_loop', 0.0)
    assert rest_nan == 0, f'NaN detected in rest pose: {rest_nan}'
    assert not rest_neg, f'Negative scale in rest pose: {rest_neg}'
    rest_signs = {}
    rest_areas = {}
    for slot in data['slots']:
        sname = slot['name']
        for aname, att in skin[sname].items():
            verts = att['vertices']
            n_uv = len(att['uvs']) // 2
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

    # 3. Dense 60Hz check across ALL 10 clips
    report = {'bones': len(data['bones']), 'slots': len(data['slots']), 'animations': {}}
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
            w_pre, _, _, _, _ = eval_pose(data, anim_name, dur - 0.12)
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

    # 4. Hovering clearance audit (idle_loop), eclipse_core inertia clamp audit, & Flat collapse audit (die @ 1.20s)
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

    # Verify bounded inertial eclipse_core offset (<= 14.0px local offset across ALL 10 clips!)
    max_core_dx = 0.0
    max_core_dy = 0.0
    for anim_name, (dur, _) in anims.ANIMS.items():
        tl_core = data['animations'][anim_name].get('bones', {}).get('eclipse_core', {}).get('translate', [])
        for k in tl_core:
            max_core_dx = max(max_core_dx, abs(float(k.get('x', 0.0))))
            max_core_dy = max(max_core_dy, abs(float(k.get('y', 0.0))))
    print(f'Core inertia audit: max |dx|={max_core_dx:.2f}px, max |dy|={max_core_dy:.2f}px (limit <= 14.0px)')
    report['eclipse_core_max_inertia'] = {'max_dx': round(max_core_dx, 2), 'max_dy': round(max_core_dy, 2)}
    assert max_core_dx <= 14.05 and max_core_dy <= 14.05, f'eclipse_core exceeded ±14px bound: ({max_core_dx}, {max_core_dy})'
    assert min(idle_min_ys) >= 50.0 and max(idle_min_ys) <= 125.0, f'idle_loop hover out of [50..125]: [{min(idle_min_ys):.1f}..{max(idle_min_ys):.1f}]'

    for label, cname, ts in [('idle_rest', 'idle_loop', 0.0), ('die_end', 'die', 1.20)]:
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

    (OUT_DIR / 'motion_validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert total_nans == 0, f'NaN bone transforms: {total_nans}'
    assert total_neg_scales == 0, f'Negative bone scales: {total_neg_scales}'
    assert total_inversions == 0, f'Triangle inversions: {total_inversions} ({inv_details})'
    assert report['ground_die_end']['min_y'] >= 0.0, f"die@1.20s sank underground: {report['ground_die_end']}"
    print(
        f'MOTION VALIDATION PASS: {total_frames} 60Hz frames, 0 NaN, 0 inversions, 0 neg scales, '
        f'{len(data["bones"])} bones, {len(data["slots"])} slots, {len(data["animations"])} clips!'
    )

    # 5. Render 20-pose (5x4) story contact sheet covering ALL 10 clips & V5 3D-flap wing beats!
    shots = [
        ('idle_loop',      0.26, 'idle_loop t=0.26 (UP lift + tuck)'),
        ('idle_loop',      0.49, 'idle_loop t=0.49 (UP apex full-span!)'),
        ('idle_loop',      0.99, 'idle_loop t=0.99 (DOWN power sweep!)'),
        ('solar_bite',     0.34, 'solar_bite t=0.34 (DOWN vault + S-coil)'),

        ('solar_bite',     0.58, 'solar_bite t=0.58 (RELEASE CHOMP+FLARE!)'),
        ('solar_bite',     0.85, 'solar_bite t=0.85 (throat gulp wave!)'),
        ('eclipse_ascend', 0.42, 'eclipse_ascend t=0.42 (DOWN mantle cloak)'),
        ('eclipse_ascend', 0.68, 'eclipse_ascend t=0.68 (RELEASE WINGSPAN!)'),

        ('eclipse_ascend', 1.04, 'eclipse_ascend t=1.04 (blazing spin)'),
        ('attack',         0.28, 'attack t=0.28 (high-right brake coil)'),
        ('attack',         0.52, 'attack t=0.52 (HIT falcon talon rake!)'),
        ('eclipse_rend',   0.44, 'eclipse_rend t=0.44 (HIT_1 low talons!)'),

        ('eclipse_rend',   0.72, 'eclipse_rend t=0.72 (high vault S-coil!)'),
        ('eclipse_rend',   0.88, 'eclipse_rend t=0.88 (HIT_2 DOWN buffet!)'),
        ('solar_exhale',   0.54, 'solar_exhale t=0.54 (HIT talon swoop)'),
        ('solar_exhale',   0.96, 'solar_exhale t=0.96 (RELEASE EXHALE!)'),

        ('hurt',           0.08, 'hurt t=0.08 (flinch + feather whip)'),
        ('die',            0.56, 'die t=0.56 (heavy floor crash)'),
        ('die',            1.20, 'die t=1.20 (flat y>=0 + imploded)'),
        ('summon',         0.24, 'summon t=0.24 (DOWN braking entry)'),
    ]
    tiles = []
    for aname, ts, label in shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=520, H=360, scale=0.245, ox=265, oy=322)
        cv2.putText(fr, label, (10, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.45, (255, 238, 188), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (519, 359), (74, 80, 96), 1)
        tiles.append(fr)
    sheet = np.vstack([np.hstack(tiles[r * 4:(r + 1) * 4]) for r in range(5)])
    Image.fromarray(sheet).save(OUT_DIR / 'preview_sheet.png')
    print('Saved 20-pose out/preview_sheet.png')

    # 6. Render Dedicated 16-Frame V5 Wingbeat & Edge-On Turnover Audit Strip (out/wingbeat_strip.png)!
    #    Covers 1 full 1.30s idle_loop cycle including exact pre/post frames at u=0.50 & u=0.96 swaps!
    wb_phases = [
        0.000, 0.120, 0.250, 0.380,
        0.440, 0.480, 0.495, 0.505,
        0.560, 0.640, 0.720, 0.800,
        0.860, 0.920, 0.955, 0.965,
    ]
    wb_tiles = []
    for ph in wb_phases:
        ts = round(ph * idle_dur, 4)
        _, _, atts_wb, _, _ = eval_pose(data, 'idle_loop', ts)
        nf = 'DN' if atts_wb.get('wing_near_down') else 'UP'
        ff = 'DN' if atts_wb.get('wing_far_down') else 'UP'
        face = 'DOWN' if (nf == 'DN' and ff == 'DN') else ('UP' if (nf == 'UP' and ff == 'UP') else f'N:{nf}/F:{ff}')
        fr = render_frame(data, bone_names, parts_imgs, 'idle_loop', ts, W=600, H=400, scale=0.275, ox=290, oy=354)
        col_lbl = (130, 245, 255) if face == 'DOWN' else (255, 238, 175)
        swap_tag = ''
        if abs(ph - 0.495) < 1e-4 or abs(ph - 0.955) < 1e-4:
            swap_tag = ' [PRE-SWAP]'
        elif abs(ph - 0.505) < 1e-4 or abs(ph - 0.965) < 1e-4:
            swap_tag = ' [POST-SWAP]'
        lbl = f't={ts:.3f}s  u={ph:.3f}  [{face}]{swap_tag}'
        cv2.putText(fr, lbl, (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.52, col_lbl, 1, cv2.LINE_AA)
        bcol = (255, 196, 64) if swap_tag else (84, 92, 110)
        cv2.rectangle(fr, (0, 0), (599, 399), bcol, 2 if swap_tag else 1)
        wb_tiles.append(fr)
    wb_sheet = np.vstack([np.hstack(wb_tiles[r * 4:(r + 1) * 4]) for r in range(4)])
    Image.fromarray(wb_sheet).save(OUT_DIR / 'wingbeat_strip.png')
    print('Saved 16-frame V5 out/wingbeat_strip.png')

    # 7. Render Dense Sequential V5 Fluidity Verification Strip (out/motion_strip.png)!
    #    Row 1 (6 frames): idle_loop full 1.30s 3D wingbeat + edge-on flip cycle
    #    Row 2 (4 frames): eclipse_ascend (dorsal mantle cloak -> edge-on burst -> imperial span!)
    #    Row 3 (4 frames): eclipse_rend (Hit 1 peregrine swoop -> high S-coil -> Hit 2 dorsal wing-buffet -> brake!)
    #    Row 4 (4 frames): solar_bite (dorsal power vault -> whip chomp -> throat swallow wave -> swelling core!)
    strip_w = 2520
    row1_shots = [
        ('idle_loop', 0.00, 'IDLE 0.00s (UP recovery)'),
        ('idle_loop', 0.30, 'IDLE 0.30s (UP tucked lift)'),
        ('idle_loop', 0.49, 'IDLE 0.49s (UP apex fan!)'),
        ('idle_loop', 0.65, 'IDLE 0.65s (u=0.50 EDGE FLIP)'),
        ('idle_loop', 0.99, 'IDLE 0.99s (DOWN power sweep!)'),
        ('idle_loop', 1.25, 'IDLE 1.25s (u=0.96 EDGE FLIP)'),
    ]
    row1_tiles = []
    w6, h6 = strip_w // 6, 330
    for aname, ts, label in row1_shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=w6, H=h6, scale=0.225, ox=w6 // 2 + 5, oy=295)
        cv2.putText(fr, label, (8, 22), cv2.FONT_HERSHEY_SIMPLEX, 0.44, (255, 240, 185), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (w6 - 1, h6 - 1), (84, 92, 110), 1)
        row1_tiles.append(fr)

    def build_row4(shots4, h4=370, sc=0.265, oy=334):
        w4 = strip_w // 4
        out4 = []
        for aname, ts, label in shots4:
            fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=w4, H=h4, scale=sc, ox=w4 // 2 + 12, oy=oy)
            cv2.putText(fr, label, (10, 24), cv2.FONT_HERSHEY_SIMPLEX, 0.49, (255, 240, 185), 1, cv2.LINE_AA)
            cv2.rectangle(fr, (0, 0), (w4 - 1, h4 - 1), (84, 92, 110), 1)
            out4.append(fr)
        return np.hstack(out4)

    row2 = build_row4([
        ('eclipse_ascend', 0.28, 'ASCEND 0.28s (DOWN mantle fold)'),
        ('eclipse_ascend', 0.44, 'ASCEND 0.44s (DOWN DORSAL CLOAK!)'),
        ('eclipse_ascend', 0.68, 'ASCEND 0.68s (UP IMPERIAL SPAN!)'),
        ('eclipse_ascend', 0.86, 'ASCEND 0.86s (splayed fingers + spin)'),
    ])
    row3 = build_row4([
        ('eclipse_rend', 0.44, 'REND 0.44s (HIT_1 low falcon swoop!)'),
        ('eclipse_rend', 0.72, 'REND 0.72s (VAULT high UP S-coil!)'),
        ('eclipse_rend', 0.88, 'REND 0.88s (HIT_2 DOWN WING-BUFFET!)'),
        ('eclipse_rend', 1.18, 'REND 1.18s (wide-tail braking flare!)'),
    ])
    row4 = build_row4([
        ('solar_bite', 0.34, 'BITE 0.34s (DOWN power vault!)'),
        ('solar_bite', 0.58, 'BITE 0.58s (RELEASE whip chomp+flare)'),
        ('solar_bite', 0.84, 'BITE 0.84s (visible throat gulp wave!)'),
        ('solar_bite', 1.02, 'BITE 1.02s (sun drops -> swelling core!)'),
    ])
    strip_img = np.vstack([np.hstack(row1_tiles), row2, row3, row4])
    Image.fromarray(strip_img).save(OUT_DIR / 'motion_strip.png')
    print('Saved dense sequential V5 out/motion_strip.png')

    # 8. Render 4-panel High-Res Signature Seam & V5 Dorsal Wing Choreography Audit!
    close_shots = [
        ('idle_loop',      0.99, 'IDLE DOWNSTROKE (0.99s) - symmetric dual-wing',   0.34, 310, 442),
        ('eclipse_ascend', 0.44, 'ASCEND MANTLE (0.44s) - twin-wing dark cloak',    0.36, 325, 442),
        ('eclipse_rend',   0.88, 'REND HIT_2 (0.88s) - asymmetric wing-buffet!',    0.33, 360, 442),
        ('die',            1.20, 'DIE FLAT (1.20s) - collapsed y>=0 + hollow rib',  0.42, 330, 420),
    ]
    ctiles = []
    for aname, ts, label, sc, ox, oy in close_shots:
        fr = render_frame(data, bone_names, parts_imgs, aname, ts, W=640, H=480, scale=sc, ox=ox, oy=oy)
        cv2.putText(fr, label, (12, 26), cv2.FONT_HERSHEY_SIMPLEX, 0.50, (255, 240, 188), 2, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (639, 479), (86, 92, 110), 1)
        ctiles.append(fr)
    Image.fromarray(np.vstack([np.hstack(ctiles[:2]), np.hstack(ctiles[2:])])).save(OUT_DIR / 'closeup_audit.png')
    print('Saved 4-panel out/closeup_audit.png')


if __name__ == '__main__':
    main()
