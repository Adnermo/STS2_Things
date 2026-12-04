"""Standalone 7-DOF Spine 4.2 Rig Builder & Exporter for ThingsGreedyTome V2 (贪婪巨著).

Full 7-DOF Spine 4.2 pipeline:
  - Exact bone setup rotation (`setup_rot`) in local coordinate frame (so flexible pages,
    tongue, ribbons, and brass chain bend/stretch/shear naturally along their own axis!)
  - Full `rotate`, `translate`, `scale`, and `shear` (`x`, `y`) bone timelines
  - Per-slot RGBA timelines + additive glow layers (`maw_glow`, etc.)
  - Clean atlas packing (`2048x2048` or `2048x1024`) with Delaunay weighted meshes
  - Exact Spine 4.2 bone matrix convention matching `libspine_godot` 1:1
"""
from __future__ import annotations

import importlib
import json
import math
import pickle
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import rigdef as R  # noqa: E402
from rigutil import Pose, clamp  # noqa: E402

NAME = R.NAME
ORIGIN = R.ORIGIN
ORDER = R.ORDER
GLOW_OF = R.GLOW_OF
GLOW_ALPHA = getattr(R, 'GLOW_ALPHA', 0.85)
GLOW_SCALE = getattr(R, 'GLOW_SCALE', 0.5)
FPS = 60

PARTS_DIR = HERE / 'parts'
OUT_DIR = HERE / 'out'
OUT_DIR.mkdir(parents=True, exist_ok=True)


def S(pt) -> tuple[float, float]:
    """Convert image pixel coords (Y-down) to Spine world coords (Y-up, relative to ORIGIN)."""
    return (float(pt[0]) - ORIGIN[0], ORIGIN[1] - float(pt[1]))


def hexcol(r: float, g: float, b: float, a: float) -> str:
    return ''.join(f'{int(round(clamp(v) * 255)):02x}' for v in (r, g, b, a))


def _bone_local_matrix(br: float, bsx: float, bsy: float, shx: float, shy: float):
    """Exact Spine 4.2 2x2 local transform matching Spine Runtime & libspine_godot."""
    rx = math.radians(br + shx)
    ry = math.radians(br + 90.0 + shy)
    return (
        math.cos(rx) * bsx,
        math.cos(ry) * bsy,
        math.sin(rx) * bsx,
        math.sin(ry) * bsy,
    )


def _mul_affine(pa, pb, pc, pd, px, py, la, lb, lc, ld, bx, by):
    return (
        pa * la + pb * lc,
        pa * lb + pb * ld,
        pc * la + pd * lc,
        pc * lb + pd * ld,
        pa * bx + pb * by + px,
        pc * bx + pd * by + py,
    )


def _inv_affine(a, b, c, d, tx, ty):
    det = a * d - b * c
    if abs(det) < 1e-12:
        return (1.0, 0.0, 0.0, 1.0, -tx, -ty)
    id_ = 1.0 / det
    ia, ib, ic, id2 = d * id_, -b * id_, -c * id_, a * id_
    return (ia, ib, ic, id2, -(ia * tx + ib * ty), -(ic * tx + id2 * ty))


class Skeleton:
    """Exact 7-DOF Spine 4.2 kinematics engine with setup rotation support."""

    def __init__(self, bone_defs):
        self.bones = []
        self.idx = {}
        self.parent = {}
        self.setup_world = {}   # name -> (wx, wy)
        self.setup_rot = {}     # name -> local setup rotation (deg)
        self.setup_wrot = {}    # name -> world setup rotation (deg)
        self.local = {}         # name -> (lx, ly) in parent's setup-rotated frame
        self.setup_mat = {}     # name -> (a,b,c,d,tx,ty) in setup pose
        self.setup_inv = {}     # name -> inverse setup matrix

        for entry in bone_defs:
            if len(entry) == 4:
                name, parent, pos_px, wrot = entry
            else:
                name, parent, pos_px = entry
                wrot = 0.0
            i = len(self.bones)
            self.idx[name] = i
            self.parent[name] = parent
            wx, wy = S(pos_px)
            self.setup_world[name] = (wx, wy)
            self.setup_wrot[name] = float(wrot)

            if parent is None:
                lx, ly = wx, wy
                lrot = float(wrot)
                mat = (*_bone_local_matrix(lrot, 1.0, 1.0, 0.0, 0.0), lx, ly)
            else:
                pmat = self.setup_mat[parent]
                pia, pib, pic, pid, pitx, pity = self.setup_inv[parent]
                lx = pia * wx + pib * wy + pitx
                ly = pic * wx + pid * wy + pity
                lrot = float(wrot) - self.setup_wrot[parent]
                lrot = (lrot + 180.0) % 360.0 - 180.0
                la, lb, lc, ld = _bone_local_matrix(lrot, 1.0, 1.0, 0.0, 0.0)
                mat = _mul_affine(*pmat, la, lb, lc, ld, lx, ly)

            self.local[name] = (lx, ly)
            self.setup_rot[name] = lrot
            self.setup_mat[name] = mat
            self.setup_inv[name] = _inv_affine(*mat)
            self.bones.append({
                'name': name,
                'parent': parent,
                'x': lx,
                'y': ly,
                'rotation': lrot,
            })

    def world(self, pose: Pose) -> dict[str, tuple[float, float, float, float, float, float]]:
        W = {}
        for b in self.bones:
            name = b['name']
            dr, dx, dy, dsx, dsy, dshx, dshy = pose.get(name, Pose.ZERO)
            lx, ly = self.local[name]
            bx = lx + dx
            by = ly + dy
            br = self.setup_rot[name] + dr
            la, lb, lc, ld = _bone_local_matrix(br, dsx, dsy, dshx, dshy)
            p = self.parent[name]
            if p is None:
                W[name] = (la, lb, lc, ld, bx, by)
            else:
                W[name] = _mul_affine(*W[p], la, lb, lc, ld, bx, by)
        return W


def _mesh_for_part(img_rgba: np.ndarray, ox: int, oy: int, spacing: int):
    """Generate clean regular quad-grid triangle mesh covering all opaque pixels (zero slivers!)."""
    h, w = img_rgba.shape[:2]
    alpha = (img_rgba[..., 3] > 6).astype(np.uint8)
    pad_k = max(5, spacing // 2)
    if pad_k % 2 == 0:
        pad_k += 1
    dil = cv2.dilate(alpha, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (pad_k, pad_k)))

    xs = list(range(0, w, spacing))
    if xs[-1] != w - 1:
        xs.append(w - 1)
    ys = list(range(0, h, spacing))
    if ys[-1] != h - 1:
        ys.append(h - 1)

    nx, ny = len(xs), len(ys)
    vid = {}
    pts_used = []

    def get_v(ix: int, iy: int) -> int:
        k = (ix, iy)
        if k not in vid:
            vid[k] = len(pts_used)
            pts_used.append((float(xs[ix]), float(ys[iy])))
        return vid[k]

    tris_used = []
    for j in range(ny - 1):
        y0, y1 = ys[j], ys[j + 1]
        for i in range(nx - 1):
            x0, x1 = xs[i], xs[i + 1]
            # Keep quad cell if ANY pixel inside its bounds is opaque/dilated
            if dil[y0:y1 + 1, x0:x1 + 1].max() == 0:
                continue
            v00 = get_v(i, j)
            v10 = get_v(i + 1, j)
            v01 = get_v(i, j + 1)
            v11 = get_v(i + 1, j + 1)
            # Spine Y-up CCW winding (image Y-down CW: (00, 01, 11) and (00, 11, 10))
            tris_used.append((v00, v01, v11))
            tris_used.append((v00, v11, v10))

    if not tris_used:
        pts_used = [(0.0, 0.0), (float(w - 1), 0.0), (float(w - 1), float(h - 1)), (0.0, float(h - 1))]
        tris_used = [(0, 3, 2), (0, 2, 1)]

    pts_arr = np.array(pts_used, dtype=np.float64)
    world_px = [(ox + float(x), oy + float(y)) for x, y in pts_arr]
    return pts_arr, world_px, tris_used


def _pack_atlas(items: list[tuple[str, Image.Image]], max_w: int = 2048, pad: int = 4):
    """Simple skyline-shelf atlas packer picking smallest power-of-two height."""
    ordered = sorted(items, key=lambda kv: (-kv[1].height, -kv[1].width))
    for H in (1024, 2048, 4096):
        x, y, row_h = pad, pad, 0
        rects = {}
        ok = True
        for name, im in ordered:
            iw, ih = im.size
            if x + iw + pad > max_w:
                x = pad
                y += row_h + pad
                row_h = 0
            if y + ih + pad > H:
                ok = False
                break
            rects[name] = (x, y, iw, ih)
            x += iw + pad
            row_h = max(row_h, ih)
        if ok:
            atlas_im = Image.new('RGBA', (max_w, H), (0, 0, 0, 0))
            for name, im in ordered:
                rx, ry, _, _ = rects[name]
                atlas_im.paste(im, (rx, ry))
            return atlas_im, rects, (max_w, H)
    raise RuntimeError('Atlas overflow > 2048x4096')


def _make_weighted_mesh_att(sk: Skeleton, part_name: str, w_px, pts_local, tris, rect, atlas_size, img_size):
    rx, ry, rw, rh = rect
    iw, ih = img_size

    # Spine 4.2 mesh UVs are strictly region-local [0..1] (libspine_godot maps them via .atlas xy/size!)
    uvs = []
    for px, py in pts_local:
        u = float(px) / max(float(iw), 1.0)
        v = float(py) / max(float(ih), 1.0)
        uvs.extend([round(u, 5), round(v, 5)])

    w_list = R.weights(part_name, w_px)
    verts = []
    for (gx, gy), bw in zip(w_px, w_list):
        swx, swy = S((gx, gy))
        verts.append(len(bw))
        for bname, weight in bw:
            ia, ib, ic, id2, itx, ity = sk.setup_inv[bname]
            lx = ia * swx + ib * swy + itx
            ly = ic * swx + id2 * swy + ity
            verts.extend([sk.idx[bname], round(float(lx), 2), round(float(ly), 2), round(float(weight), 5)])

    tri_flat = [i for t3 in tris for i in t3]
    return {
        'type': 'mesh',
        'uvs': uvs,
        'triangles': tri_flat,
        'vertices': verts,
        'hull': 0,
        'width': rw,
        'height': rh,
    }


def build() -> None:
    meta = json.loads((PARTS_DIR / 'meta.json').read_text('utf-8'))
    sk = Skeleton(R.BONES)

    # Collect all atlas textures (parts + glow sprites)
    atlas_items: list[tuple[str, Image.Image]] = []
    part_imgs: dict[str, np.ndarray] = {}
    for pname in ORDER:
        im = Image.open(PARTS_DIR / f'{pname}.png').convert('RGBA')
        atlas_items.append((pname, im))
        part_imgs[pname] = np.asarray(im)

    for gname, base_part in GLOW_OF.items():
        gp = PARTS_DIR / f'{gname}.png'
        gim = Image.open(gp).convert('RGBA')
        if GLOW_SCALE != 1.0:
            nw = max(8, int(round(gim.width * GLOW_SCALE)))
            nh = max(8, int(round(gim.height * GLOW_SCALE)))
            gim = gim.resize((nw, nh), Image.Resampling.LANCZOS)
        atlas_items.append((gname, gim))

    atlas_im, rects, atlas_size = _pack_atlas(atlas_items)
    atlas_im.save(OUT_DIR / f'{NAME}.png')

    # Write Spine 4.2 .atlas file (exact libspine_godot convention)
    lines = [
        f'{NAME}.png',
        f'size: {atlas_size[0]},{atlas_size[1]}',
        'format: RGBA8888',
        'filter: Linear,Linear',
        'repeat: none',
    ]
    for tex_name, (rx, ry, rw, rh) in rects.items():
        lines.extend([
            tex_name,
            '  rotate: false',
            f'  xy: {rx}, {ry}',
            f'  size: {rw}, {rh}',
            f'  orig: {rw}, {rh}',
            '  offset: 0, 0',
            '  index: -1',
        ])
    (OUT_DIR / f'{NAME}.atlas').write_text('\n'.join(lines) + '\n', encoding='utf-8', newline='\n')

    # Build slots & weighted mesh attachments
    slots = []
    attachments = {}
    meshes_meta = {}
    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))

    # Map glow slots to draw right after their host part (or at specified order)
    glow_after = {}
    for gname, host in GLOW_OF.items():
        glow_after.setdefault(host, []).append(gname)

    total_verts = 0
    total_tris = 0
    for pname in ORDER:
        m = meta[pname]
        spacing = R.SPACING.get(pname, 24)
        pts_local, w_px, tris = _mesh_for_part(part_imgs[pname], m['x'], m['y'], spacing)
        host_bone = R.SKIN[pname][0][0]
        att = _make_weighted_mesh_att(
            sk, pname, w_px, pts_local, tris, rects[pname], atlas_size,
            (part_imgs[pname].shape[1], part_imgs[pname].shape[0]),
        )
        total_verts += len(pts_local)
        total_tris += len(tris)

        slot_entry = {
            'name': pname,
            'bone': host_bone,
            'attachment': pname,
        }
        if pname in hidden_at_rest:
            slot_entry['color'] = 'ffffff00'
        slots.append(slot_entry)
        attachments[pname] = {pname: att}
        meshes_meta[pname] = {'world': w_px}

        for gname in glow_after.get(pname, []):
            gm = meta.get(gname, m)
            gim_full = np.asarray(Image.open(PARTS_DIR / f'{gname}.png').convert('RGBA'))
            g_pts, g_wpx, g_tris = _mesh_for_part(gim_full, gm['x'], gm['y'], max(spacing, 28))
            g_att = _make_weighted_mesh_att(
                sk, pname, g_wpx, g_pts, g_tris, rects[gname], atlas_size,
                (gim_full.shape[1], gim_full.shape[0]),
            )
            slots.append({
                'name': gname,
                'bone': host_bone,
                'attachment': gname,
                'color': 'ffffff00',
                'blend': 'additive',
            })
            attachments[gname] = {gname: g_att}
            meshes_meta[gname] = {'world': g_wpx}
            total_verts += len(g_pts)
            total_tris += len(g_tris)

    rig_static = {
        'bones': sk.bones,
        'slots': slots,
        'attachments': attachments,
        'mesh': meshes_meta,
    }
    (OUT_DIR / 'rig_static.json').write_text(json.dumps(rig_static), encoding='utf-8')
    print(
        f'Built V2 7-DOF static rig: atlas={atlas_size[0]}x{atlas_size[1]}, '
        f'bones={len(sk.bones)}, slots={len(slots)}, verts={total_verts}, tris={total_tris}'
    )


def reduce_keys(times: list[float], vals: list[tuple[float, ...]], tols: tuple[float, ...]) -> list[int]:
    """RDP-like keyframe reducer preserving endpoints and exact curve accuracy."""
    n = len(times)
    if n <= 2:
        return list(range(n))

    keep = [False] * n
    keep[0] = True
    keep[-1] = True
    stack = [(0, n - 1)]
    dims = len(tols)
    while stack:
        a, b = stack.pop()
        if b - a <= 1:
            continue
        ta, tb = times[a], times[b]
        dt = max(tb - ta, 1e-9)
        va, vb = vals[a], vals[b]
        worst_i = -1
        worst_r = 1.0
        for i in range(a + 1, b):
            u = (times[i] - ta) / dt
            vi = vals[i]
            for d in range(dims):
                err = abs(vi[d] - (va[d] + (vb[d] - va[d]) * u)) / tols[d]
                if err > worst_r:
                    worst_r = err
                    worst_i = i
        if worst_i != -1:
            keep[worst_i] = True
            stack.append((a, worst_i))
            stack.append((worst_i, b))
    return [i for i, k in enumerate(keep) if k]


def simulate_clip(sk: Skeleton, A, name: str, dur: float, loop: bool):
    n = int(math.ceil(dur * FPS - 1e-9))
    dt = dur / max(n, 1)
    post = getattr(R, 'post', None)
    out = []
    for k in range(n + 1):
        tt = (k * dt) % dur if (loop and k < n) else min(k * dt, dur)
        if loop and k == n:
            tt = 0.0
        f = A.FUNCS[name](tt)
        P = Pose(f.P)
        if post:
            post(P, sk.world(P), f, sk)
        slot_rgba = {s: tuple(c) for s, c in f.extra.get('slot_rgba', {}).items()}
        out.append({
            't': round(k * dt, 5),
            'pose': dict(P),
            'glow': {g: clamp(f.glow.get(g, 0.0)) for g in GLOW_OF},
            'tint': tuple(f.tint),
            'slot_rgba': slot_rgba,
        })
    if loop:
        out[-1] = dict(out[0], t=round(dur, 5))
    return out


def build_anim_json(sk: Skeleton, rig: dict, frames: list[dict], glow_alpha: float) -> dict:
    times = [f['t'] for f in frames]
    bones = {}
    for b in sk.idx:
        rot = [(f['pose'].get(b, Pose.ZERO)[0],) for f in frames]
        tr = [tuple(f['pose'].get(b, Pose.ZERO)[1:3]) for f in frames]
        sc = [tuple(f['pose'].get(b, Pose.ZERO)[3:5]) for f in frames]
        sh = [tuple(f['pose'].get(b, Pose.ZERO)[5:7]) for f in frames]
        tl = {}
        if any(abs(v[0]) > 1e-3 for v in rot):
            ks = reduce_keys(times, rot, (0.04,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in tr):
            ks = reduce_keys(times, tr, (0.05, 0.05))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 2), 'y': round(tr[k][1], 2)} for k in ks]
        if any(abs(v[0] - 1.0) > 1e-4 or abs(v[1] - 1.0) > 1e-4 for v in sc):
            ks = reduce_keys(times, sc, (0.0005, 0.0005))
            tl['scale'] = [{'time': round(times[k], 4), 'x': round(sc[k][0], 4), 'y': round(sc[k][1], 4)} for k in ks]
        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in sh):
            ks = reduce_keys(times, sh, (0.04, 0.04))
            tl['shear'] = [{'time': round(times[k], 4), 'x': round(sh[k][0], 3), 'y': round(sh[k][1], 3)} for k in ks]
        if tl:
            for arr in tl.values():
                if arr[0]['time'] == 0:
                    del arr[0]['time']
            bones[b] = tl

    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    slots = {}
    for g in GLOW_OF:
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(g, (1.0, 1.0, 1.0, 1.0))
            a = clamp(glow_alpha * f['glow'].get(g, 0.0) * gt[3] * ov[3])
            vals.append((clamp(ov[0]), clamp(ov[1]), clamp(ov[2]), a))
        ks = reduce_keys(times, vals, (0.005,) * 4)
        slots[g] = {'rgba': [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]}

    for s in rig['slots']:
        sname = s['name']
        if sname in GLOW_OF:
            continue
        default_a = 0.0 if sname in hidden_at_rest else 1.0
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
            vals.append((
                clamp(gt[0] * ov[0]),
                clamp(gt[1] * ov[1]),
                clamp(gt[2] * ov[2]),
                clamp(gt[3] * ov[3]),
            ))
        if sname in hidden_at_rest or any(any(abs(c - 1.0) > 1e-3 for c in v) for v in vals):
            ks = reduce_keys(times, vals, (0.004,) * 4)
            slots[sname] = {'rgba': [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]}

    for sl in slots.values():
        for arr in sl.values():
            if arr and arr[0].get('time') == 0:
                del arr[0]['time']
    return {'bones': bones, 'slots': slots}


def export() -> None:
    rig = json.loads((OUT_DIR / 'rig_static.json').read_text('utf-8'))
    sk = Skeleton(R.BONES)
    A = importlib.import_module('anims')

    anim_json = {}
    allframes = {}
    for name, (dur, loop) in A.ANIMS.items():
        fr = simulate_clip(sk, A, name, dur, loop)
        allframes[name] = fr
        anim_json[name] = build_anim_json(sk, rig, fr, GLOW_ALPHA)

    bones_json = []
    for b in sk.bones:
        e = {'name': b['name']}
        if b['parent']:
            e['parent'] = b['parent']
        if abs(b['x']) > 1e-5:
            e['x'] = round(b['x'], 2)
        if abs(b['y']) > 1e-5:
            e['y'] = round(b['y'], 2)
        if abs(b['rotation']) > 1e-4:
            e['rotation'] = round(b['rotation'], 3)
        bones_json.append(e)

    allw = np.array([S(p) for m in rig['mesh'].values() for p in m['world']])
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)
    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '2',
            'spine': '4.2.0',
            'x': round(float(x0), 2),
            'y': round(float(y0), 2),
            'width': round(float(x1 - x0), 2),
            'height': round(float(y1 - y0), 2),
            'images': './',
            'audio': '',
        },
        'bones': bones_json,
        'slots': rig['slots'],
        'skins': [{'name': 'default', 'attachments': rig['attachments']}],
        'animations': anim_json,
    }
    (OUT_DIR / f'{NAME}.json').write_text(json.dumps(skel, separators=(',', ':')), encoding='utf-8')
    with open(OUT_DIR / 'frames.pkl', 'wb') as fp:
        pickle.dump(allframes, fp)
    print(
        f'Exported V2 7-DOF Spine 4.2 JSON: bones={len(bones_json)}, '
        f'bounds=({x0:.1f},{y0:.1f})..({x1:.1f},{y1:.1f}) size={x1-x0:.1f}x{y1-y0:.1f}, '
        f'clips={{' + ', '.join(f"{k}: {len(v)}" for k, v in allframes.items()) + '}'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
