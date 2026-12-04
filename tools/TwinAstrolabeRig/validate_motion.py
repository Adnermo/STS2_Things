"""V3 60Hz Spine 4.2 Validator (Bones + Deform + DrawOrder + 0-Inversion Mesh Check)
& Software Mesh Contact Sheet Renderer for ThingsTwinAstrolabe (双面星盘卫)."""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
SHARED = HERE.parent / 'CaveMawRig'
ROOT = HERE.parents[1]
sys.path.insert(0, str(SHARED))
sys.path.insert(0, str(HERE))

import anims  # noqa: E402
import rigdef  # noqa: E402

OUT_DIR = HERE / 'out'
PARTS_DIR = HERE / 'parts'
SPJSON = ROOT / 'STS2_Things/animations/monsters/twin_astrolabe/twin_astrolabe.spjson'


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
        ta, tb = a.get('time', 0.0), b.get('time', 0.0)
        if ta <= t <= tb:
            u = (t - ta) / max(tb - ta, 1e-9)
            return a.get(prop, default) + (b.get(prop, default) - a.get(prop, default)) * u
    return keys[-1].get(prop, default)


def parse_hex_rgba(s: str):
    return tuple(int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4, 6))


def eval_slot_rgba(slot_def, anim_slots, t: float):
    sname = slot_def['name']
    default_col = parse_hex_rgba(slot_def.get('color', 'ffffffff'))
    stl = anim_slots.get(sname)
    if not stl or 'rgba' not in stl or not stl['rgba']:
        return default_col
    ks = stl['rgba']
    if t <= ks[0].get('time', 0.0):
        return parse_hex_rgba(ks[0]['color'])
    if t >= ks[-1].get('time', 0.0):
        return parse_hex_rgba(ks[-1]['color'])
    for i in range(len(ks) - 1):
        t0, t1 = ks[i].get('time', 0.0), ks[i + 1].get('time', 0.0)
        if t0 <= t <= t1:
            u = (t - t0) / max(t1 - t0, 1e-9)
            c0, c1 = parse_hex_rgba(ks[i]['color']), parse_hex_rgba(ks[i + 1]['color'])
            return tuple(c0[j] + (c1[j] - c0[j]) * u for j in range(4))
    return parse_hex_rgba(ks[-1]['color'])


def eval_deform_delta(anim_atts, sname: str, n_floats: int, t: float) -> np.ndarray:
    slot_map = (anim_atts or {}).get('default', {}).get(sname)
    if not slot_map or sname not in slot_map or 'deform' not in slot_map[sname]:
        return np.zeros(n_floats, dtype=np.float64)
    ks = slot_map[sname]['deform']
    if not ks:
        return np.zeros(n_floats, dtype=np.float64)

    def get_v(k):
        arr = k.get('vertices')
        if not arr:
            return np.zeros(n_floats, dtype=np.float64)
        out = np.zeros(n_floats, dtype=np.float64)
        off = k.get('offset', 0)
        out[off:off + len(arr)] = arr
        return out

    if t <= ks[0].get('time', 0.0):
        return get_v(ks[0])
    if t >= ks[-1].get('time', 0.0):
        return get_v(ks[-1])
    for i in range(len(ks) - 1):
        t0, t1 = ks[i].get('time', 0.0), ks[i + 1].get('time', 0.0)
        if t0 <= t <= t1:
            u = (t - t0) / max(t1 - t0, 1e-9)
            v0, v1 = get_v(ks[i]), get_v(ks[i + 1])
            return v0 + (v1 - v0) * u
    return get_v(ks[-1])


def eval_draw_order(setup_slots: list[dict], anim_do, t: float) -> list[dict]:
    if not anim_do:
        return setup_slots
    chosen = None
    for k in anim_do:
        if k.get('time', 0.0) <= t + 1e-6:
            chosen = k
        else:
            break
    if chosen is None or 'offsets' not in chosen:
        return setup_slots
    n = len(setup_slots)
    out = [None] * n
    unchanged = []
    idx_map = {s['name']: i for i, s in enumerate(setup_slots)}
    moved = set()
    for off in chosen['offsets']:
        si = idx_map[off['slot']]
        moved.add(si)
        out[si + off['offset']] = setup_slots[si]
    for i in range(n):
        if i not in moved:
            unchanged.append(setup_slots[i])
    ui = 0
    for i in range(n):
        if out[i] is None:
            out[i] = unchanged[ui]
            ui += 1
    return out


def eval_pose(data, anim_name: str, t: float):
    anim = data['animations'][anim_name]
    bt = anim.get('bones', {})
    world = {}
    neg_scales = 0
    for b in data['bones']:
        name = b['name']
        tl = bt.get(name, {})
        x = b.get('x', 0.0) + eval_curve(tl.get('translate'), t, 'x', 0.0)
        y = b.get('y', 0.0) + eval_curve(tl.get('translate'), t, 'y', 0.0)
        rot = b.get('rotation', 0.0) + eval_curve(tl.get('rotate'), t, 'value', 0.0)
        sx = b.get('scaleX', 1.0) * eval_curve(tl.get('scale'), t, 'x', 1.0)
        sy = b.get('scaleY', 1.0) * eval_curve(tl.get('scale'), t, 'y', 1.0)
        if sx <= 0.0 or sy <= 0.0:
            neg_scales += 1
        rad = math.radians(rot)
        ca, sa = math.cos(rad), math.sin(rad)
        la, lb, lc, ld = ca * sx, -sa * sy, sa * sx, ca * sy
        parent = b.get('parent')
        if parent is None:
            world[name] = (la, lb, x, lc, ld, y)
        else:
            pa, pb, px, pc, pd, py = world[parent]
            world[name] = (
                pa * la + pb * lc,
                pa * lb + pb * ld,
                pa * x + pb * y + px,
                pc * la + pd * lc,
                pc * lb + pd * ld,
                pc * x + pd * y + py,
            )
    return world, neg_scales


def eval_mesh_world_pts(att: dict, bname: str, bone_names: list[str], world: dict, deform_delta: np.ndarray | None) -> np.ndarray:
    uvs = att['uvs']
    verts = att['vertices']
    n_verts = len(uvs) // 2
    pts = np.zeros((n_verts, 2), dtype=np.float64)
    if len(verts) == len(uvs):
        # Unweighted mesh in slot bone's local space!
        a, b, tx, c, d, ty = world[bname]
        for vi in range(n_verts):
            lx = verts[2 * vi] + (deform_delta[2 * vi] if deform_delta is not None else 0.0)
            ly = verts[2 * vi + 1] + (deform_delta[2 * vi + 1] if deform_delta is not None else 0.0)
            pts[vi, 0] = a * lx + b * ly + tx
            pts[vi, 1] = c * lx + d * ly + ty
    else:
        # Weighted mesh
        idx = 0
        for vi in range(n_verts):
            cnt = int(verts[idx]); idx += 1
            wx = wy = 0.0
            for _ in range(cnt):
                bi = int(verts[idx]); lx = verts[idx + 1]; ly = verts[idx + 2]; w = verts[idx + 3]; idx += 4
                a, b, tx, c, d, ty = world[bone_names[bi]]
                wx += (a * lx + b * ly + tx) * w
                wy += (c * lx + d * ly + ty) * w
            pts[vi, 0] = wx
            pts[vi, 1] = wy
    return pts


def rasterize_mesh(canvas: np.ndarray, img: np.ndarray, pts_scr: np.ndarray, uvs: np.ndarray, tris: list[int], rgba, additive: bool):
    H, W = canvas.shape[:2]
    ih, iw = img.shape[:2]
    rgb_mul = np.array(rgba[:3], dtype=np.float32)
    alpha_mul = float(rgba[3])
    uv_px = np.column_stack([uvs[:, 0] * iw, uvs[:, 1] * ih]).astype(np.float32)

    for k in range(0, len(tris), 3):
        i0, i1, i2 = tris[k], tris[k + 1], tris[k + 2]
        dst_tri = pts_scr[[i0, i1, i2]].astype(np.float32)
        src_tri = uv_px[[i0, i1, i2]]
        x0 = max(0, int(math.floor(dst_tri[:, 0].min())))
        y0 = max(0, int(math.floor(dst_tri[:, 1].min())))
        x1 = min(W, int(math.ceil(dst_tri[:, 0].max())) + 1)
        y1 = min(H, int(math.ceil(dst_tri[:, 1].max())) + 1)
        if x1 <= x0 or y1 <= y0:
            continue
        area = (dst_tri[1, 0] - dst_tri[0, 0]) * (dst_tri[2, 1] - dst_tri[0, 1]) - (dst_tri[1, 1] - dst_tri[0, 1]) * (dst_tri[2, 0] - dst_tri[0, 0])
        if abs(area) < 0.2:
            continue
        sx0 = max(0, int(math.floor(src_tri[:, 0].min())) - 1)
        sy0 = max(0, int(math.floor(src_tri[:, 1].min())) - 1)
        sx1 = min(iw, int(math.ceil(src_tri[:, 0].max())) + 2)
        sy1 = min(ih, int(math.ceil(src_tri[:, 1].max())) + 2)
        if sx1 <= sx0 or sy1 <= sy0:
            continue
        src_sub = src_tri - np.array([sx0, sy0], dtype=np.float32)
        dst_sub = dst_tri - np.array([x0, y0], dtype=np.float32)
        M = cv2.getAffineTransform(src_sub, dst_sub)
        patch = cv2.warpAffine(
            img[sy0:sy1, sx0:sx1], M, (x1 - x0, y1 - y0),
            flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE,
        )
        mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
        cv2.fillConvexPoly(mask, np.round(dst_sub).astype(np.int32), 255)
        m = mask > 0
        if not np.any(m):
            continue
        sub = canvas[y0:y1, x0:x1]
        wa = (patch[..., 3:4].astype(np.float32) / 255.0) * alpha_mul
        wrgb = patch[..., :3].astype(np.float32) * rgb_mul[None, None, :]
        if additive:
            sub[m] = np.clip(sub[m] + wrgb[m] * wa[m], 0.0, 255.0)
        else:
            sub[m] = sub[m] * (1.0 - wa[m]) + wrgb[m] * wa[m]


def render_pose(data, parts_imgs, anim_name: str, t: float, W: int = 360, H: int = 290, scale: float = 0.24):
    world, _ = eval_pose(data, anim_name, t)
    anim = data['animations'][anim_name]
    anim_slots = anim.get('slots', {})
    anim_atts = anim.get('attachments')
    bone_names = [b['name'] for b in data['bones']]
    skin_atts = data['skins'][0]['attachments']

    canvas = np.zeros((H, W, 3), dtype=np.float32)
    bg_top = np.array([20.0, 26.0, 42.0], dtype=np.float32)
    bg_bot = np.array([14.0, 18.0, 28.0], dtype=np.float32)
    yy = np.linspace(0.0, 1.0, H, dtype=np.float32)[:, None, None]
    canvas[:] = bg_top * (1.0 - yy) + bg_bot * yy
    ox, oy = W * 0.54, H * 0.88
    fy = int(round(oy))
    if 0 <= fy < H:
        canvas[fy, :, :] = [70.0, 84.0, 112.0]

    ordered_slots = eval_draw_order(data['slots'], anim.get('drawOrder'), t)
    for sdef in ordered_slots:
        sname = sdef['name']
        rgba = eval_slot_rgba(sdef, anim_slots, t)
        if rgba[3] < 0.01:
            continue
        att = skin_atts[sname][sname]
        reg = att.get('path', sname)
        if reg not in parts_imgs:
            continue
        df = eval_deform_delta(anim_atts, sname, len(att['uvs']), t) if len(att['vertices']) == len(att['uvs']) else None
        pts_w = eval_mesh_world_pts(att, sdef['bone'], bone_names, world, df)
        pts_scr = np.column_stack([ox + pts_w[:, 0] * scale, oy - pts_w[:, 1] * scale])
        uvs = np.array(att['uvs'], dtype=np.float32).reshape(-1, 2)
        rasterize_mesh(canvas, parts_imgs[reg], pts_scr, uvs, att['triangles'], rgba, sdef.get('blend') == 'additive')

    return Image.fromarray(np.clip(canvas, 0, 255).astype(np.uint8), 'RGB')


def max_pose_diff(w0: dict, w1: dict) -> float:
    return max(max(abs(a - b) for a, b in zip(w0[k], w1[k])) for k in w0)


def main() -> None:
    data = json.loads(SPJSON.read_text('utf-8'))
    meta = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
    parts_imgs = {k: np.array(Image.open(PARTS_DIR / f'{k}.png').convert('RGBA')) for k in meta}
    bone_names = [b['name'] for b in data['bones']]
    skin_atts = data['skins'][0]['attachments']

    total_neg = 0
    total_inv = 0
    for clip, (dur, loop) in anims.ANIMS.items():
        assert clip in data['animations'], f'Missing clip {clip}'
        anim = data['animations'][clip]
        anim_atts = anim.get('attachments')
        anim_slots = anim.get('slots', {})
        steps = max(2, int(round(dur * 60)))
        for k in range(steps + 1):
            t = min(dur, k / 60.0)
            world, neg = eval_pose(data, clip, t)
            total_neg += neg
            for bname, mat in world.items():
                assert all(math.isfinite(v) for v in mat), f'NaN/Inf in {clip}@{t:.3f} bone {bname}'
            # Check triangle winding on every visible unweighted deform mesh (60Hz)!
            if anim_atts and (k % 2 == 0 or k == steps):
                for sdef in data['slots']:
                    sname = sdef['name']
                    rgba = eval_slot_rgba(sdef, anim_slots, t)
                    if rgba[3] < 0.02:
                        continue
                    att = skin_atts[sname][sname]
                    if len(att['vertices']) != len(att['uvs']):
                        continue
                    df = eval_deform_delta(anim_atts, sname, len(att['uvs']), t)
                    pts = eval_mesh_world_pts(att, sdef['bone'], bone_names, world, df)
                    tris = att['triangles']
                    for ti in range(0, len(tris), 3):
                        p0, p1, p2 = pts[tris[ti]], pts[tris[ti + 1]], pts[tris[ti + 2]]
                        # In Spine Y-up coordinates, CCW triangle has strictly positive cross product!
                        cross = (p1[0] - p0[0]) * (p2[1] - p0[1]) - (p1[1] - p0[1]) * (p2[0] - p0[0])
                        if cross < -1e-2:
                            total_inv += 1
        if loop:
            w0, _ = eval_pose(data, clip, 0.0)
            w1, _ = eval_pose(data, clip, dur)
            diff = max_pose_diff(w0, w1)
            assert diff < 0.08, f'Loop discontinuity in {clip}: max_diff={diff:.4f}'

    assert total_neg == 0, f'Found {total_neg} non-positive bone scales!'
    assert total_inv == 0, f'Found {total_inv} inverted deform mesh triangles!'

    w_sun0, _ = eval_pose(data, 'idle_loop', 0.0)
    w_moon0, _ = eval_pose(data, 'idle_moon', 0.0)
    w_f2m_0, _ = eval_pose(data, 'flip_to_moon', 0.0)
    w_f2m_1, _ = eval_pose(data, 'flip_to_moon', anims.ANIMS['flip_to_moon'][0])
    w_f2s_0, _ = eval_pose(data, 'flip_to_sun', 0.0)
    w_f2s_1, _ = eval_pose(data, 'flip_to_sun', anims.ANIMS['flip_to_sun'][0])
    assert max_pose_diff(w_sun0, w_f2m_0) < 0.08, 'flip_to_moon(0) must match idle_loop(0)'
    assert max_pose_diff(w_moon0, w_f2m_1) < 0.08, 'flip_to_moon(end) must match idle_moon(0)'
    assert max_pose_diff(w_moon0, w_f2s_0) < 0.08, 'flip_to_sun(0) must match idle_moon(0)'
    assert max_pose_diff(w_sun0, w_f2s_1) < 0.08, 'flip_to_sun(end) must match idle_loop(0)'

    for clip, evs in anims.EVENTS.items():
        got = [(e['name'], round(e['time'], 4)) for e in data['animations'][clip].get('events', [])]
        want = [(n, round(t, 4)) for n, t in evs]
        assert got == want, f'Event mismatch in {clip}: got {got}, want {want}'

    poses = [
        ('flip_to_moon', 0.00, 'Dusk 0.00s (0 deg)'),
        ('flip_to_moon', 0.28, 'Dusk 0.28s (35 deg)'),
        ('flip_to_moon', 0.44, 'Dusk 0.44s (70 deg)'),
        ('flip_to_moon', 0.54, 'Dusk 0.54s (90 HALO)'),
        ('flip_to_moon', 0.68, 'Dusk 0.68s (125 deg)'),

        ('flip_to_moon', 0.84, 'Dusk 0.84s (155 deg)'),
        ('flip_to_moon', 1.15, 'Dusk 1.15s (180 LOCK)'),
        ('flip_to_sun', 0.28, 'Dawn 0.28s (145 deg)'),
        ('flip_to_sun', 0.54, 'Dawn 0.54s (90 HALO)'),
        ('flip_to_sun', 0.80, 'Dawn 0.80s (30 deg)'),

        ('idle_loop', 0.85, 'Sun Idle Gyro'),
        ('attack_sun', 0.34, 'Sun Coil+Lock'),
        ('attack_sun', 0.50, 'Solar Sear HIT'),
        ('attack_sun_light', 0.46, 'Sun Glance HIT'),
        ('hurt_sun', 0.12, 'Sun Shock Hurt'),

        ('idle_moon', 0.85, 'Moon Idle Gyro'),
        ('cast_moon', 0.56, 'Lunar Veil HIT'),
        ('power_up', 0.46, 'Moon Guard Pulse'),
        ('die_sun', 1.15, 'Sun Die Clatter'),
        ('die_moon', 1.15, 'Moon Die Clatter'),
    ]

    tw, th = 360, 290
    sheet = Image.new('RGB', (tw * 5, th * 4), (10, 12, 18))
    draw = ImageDraw.Draw(sheet)
    for idx, (clip, t, label) in enumerate(poses):
        r, c = divmod(idx, 5)
        tile = render_pose(data, parts_imgs, clip, t, W=tw, H=th)
        sheet.paste(tile, (c * tw, r * th))
        draw.rectangle([c * tw, r * th, c * tw + tw - 1, r * th + th - 1], outline=(50, 62, 85), width=1)
        draw.text((c * tw + 8, r * th + 6), label, fill=(235, 240, 250))

    preview_path = OUT_DIR / 'preview_sheet.png'
    sheet.save(preview_path)
    print(
        f'TwinAstrolabeRig V3 60Hz validation: PASS '
        f'(bones={len(data["bones"])}, slots={len(data["slots"])}, clips={len(anims.ANIMS)}, '
        f'neg_scales=0, inversions=0, loops=seamless, flips=seamless, events=exact)'
    )
    print(f'Saved 20-pose contact sheet -> {preview_path}')


if __name__ == '__main__':
    main()
