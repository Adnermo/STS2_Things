"""Spine 4.2 Rig Builder, Atlas Packer & Per-Slot RGBA Exporter for ThingsTimewarpPocketwatch V2."""
from __future__ import annotations

import importlib
import json
import math
import os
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
GLOW_OF = getattr(R, 'GLOW_OF', {})
CHAINS = getattr(R, 'CHAINS', {})
FPS = 60


def S(p):
    return (round(p[0] - ORIGIN[0], 2), round(ORIGIN[1] - p[1], 2))


def bone_list():
    return [dict(name=n, parent=p, pos=tuple(pos)) for n, p, pos in R.BONES]


class Skel:
    def __init__(self, bones):
        self.bones = bones
        self.idx = {b['name']: i for i, b in enumerate(bones)}
        self.setup = {b['name']: S(b['pos']) for b in bones}
        self.parent = {b['name']: b['parent'] for b in bones}
        self.local = {}
        for b in bones:
            p = b['parent']
            sp = self.setup[b['name']]
            self.local[b['name']] = sp if p is None else (sp[0] - self.setup[p][0], sp[1] - self.setup[p][1])

    def world(self, pose):
        W = {}
        for b in self.bones:
            n = b['name']
            val = pose.get(n, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            if len(val) == 5:
                r, dx, dy, sx, sy = val
                shx = shy = 0.0
            else:
                r, dx, dy, sx, sy, shx, shy = val
            lx, ly = self.local[n]
            ax = math.radians(r + shx)
            ay = math.radians(r + 90.0 + shy)
            M = np.array([
                [math.cos(ax) * sx, math.cos(ay) * sy, lx + dx],
                [math.sin(ax) * sx, math.sin(ay) * sy, ly + dy],
                [0.0, 0.0, 1.0],
            ])
            W[n] = M if b['parent'] is None else W[b['parent']] @ M
        return W


def build():
    os.makedirs(HERE / 'out', exist_ok=True)
    meta = json.loads((HERE / 'parts/meta.json').read_text('utf-8'))
    bones = bone_list()
    bidx = {b['name']: i for i, b in enumerate(bones)}
    bpos = {b['name']: b['pos'] for b in bones}

    GS = getattr(R, 'GLOW_SCALE', 0.5)
    imgs = {}
    for n in R.ORDER + list(GLOW_OF):
        im = Image.open(HERE / f'parts/{n}.png').convert('RGBA')
        if n in GLOW_OF and n not in getattr(R, 'NOSCALE', ()):
            im = im.resize((max(1, round(im.width * GS)), max(1, round(im.height * GS))), Image.LANCZOS)
        imgs[n] = im

    PAD = 2

    def pack(PW, PH):
        rects = {}
        x = y = shelf = 0
        for n in sorted(imgs, key=lambda k: -imgs[k].height):
            w, h = imgs[n].width + 2 * PAD, imgs[n].height + 2 * PAD
            if x + w > PW:
                x = 0
                y += shelf
                shelf = 0
            if y + h > PH:
                return None
            rects[n] = (x + PAD, y + PAD)
            x += w
            shelf = max(shelf, h)
        return rects

    PW = PH = 2048
    rects = None
    for cand_w, cand_h in [(1024, 1024), (2048, 1024), (2048, 1536), (2048, 2048), (4096, 2048)]:
        rects = pack(cand_w, cand_h)
        if rects:
            PW, PH = cand_w, cand_h
            break
    assert rects is not None, 'Failed to pack atlas!'

    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for n, (x, y) in rects.items():
        page.paste(imgs[n], (x, y))
    P = np.array(page).astype(np.float32)
    known = P[..., 3] > 0
    col = P[..., :3].copy()
    for _ in range(6):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & (~known)
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    P[..., :3] = col
    Image.fromarray(np.clip(P, 0, 255).astype(np.uint8)).save(HERE / f'out/{NAME}.png', optimize=True)

    atlas = [f'{NAME}.png', f'size: {PW},{PH}', 'format: RGBA8888', 'filter: Linear,Linear', 'repeat: none']
    for n, (x, y) in rects.items():
        w, h = imgs[n].size
        atlas += [
            n,
            '  rotate: false',
            f'  xy: {x}, {y}',
            f'  size: {w}, {h}',
            f'  orig: {w}, {h}',
            '  offset: 0, 0',
            '  index: -1',
        ]
    (HERE / f'out/{NAME}.atlas').write_text('\n'.join(atlas) + '\n', encoding='utf-8', newline='\n')

    SPC = getattr(R, 'SPACING', {})

    def grid_mesh(n, spacing):
        al = np.array(Image.open(HERE / f'parts/{n}.png'))[..., 3]
        h, w = al.shape
        xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
        ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
        occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
        vid = {}
        verts = []
        tris = []

        def V(i, j):
            if (i, j) not in vid:
                vid[(i, j)] = len(verts)
                verts.append((xs[i], ys[j]))
            return vid[(i, j)]

        for j in range(len(ys) - 1):
            for i in range(len(xs) - 1):
                if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                    a, b, c, d = V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1)
                    tris += [a, b, c, a, c, d]
        verts = np.array(verts, float)
        uvs = np.stack([verts[:, 0] / w, verts[:, 1] / h], 1)
        return verts + np.array([meta[n]['x'], meta[n]['y']]), uvs, tris

    def spine_vertices(world, wts):
        out = []
        for p, wl in zip(world, wts):
            sp = S(p)
            out.append(len(wl))
            for b, w in wl:
                bp = S(bpos[b])
                out += [bidx[b], round(sp[0] - bp[0], 2), round(sp[1] - bp[1], 2), round(w, 4)]
        return out

    slot_list = []
    for n in R.ORDER:
        slot_list.append(n)
        for g, base in GLOW_OF.items():
            if base == n:
                slot_list.append(g)
    slot_list += [g for g in GLOW_OF if g not in slot_list]

    attachments = {}
    slots = []
    mesh = {}
    for n in slot_list:
        base = GLOW_OF.get(n, n)
        mesh_source = base if n in GLOW_OF else n
        world, uvs, tris = grid_mesh(mesh_source, SPC.get(mesh_source, 24))
        wts = R.weights(getattr(R, 'GLOW_SKIN', {}).get(n, base), world)
        mesh[n] = dict(world=world.tolist(), uvs=uvs.tolist(), tris=tris, wts=wts)
        attachments[n] = {
            n: {
                'type': 'mesh',
                'uvs': [round(float(v), 5) for v in uvs.flatten()],
                'triangles': tris,
                'vertices': spine_vertices(world, wts),
                'hull': 0,
                'width': meta[n]['w'],
                'height': meta[n]['h'],
            }
        }
        sl = {'name': n, 'bone': R.SKIN[getattr(R, 'GLOW_SKIN', {}).get(n, base)][0][0], 'attachment': n}
        if n in GLOW_OF:
            sl['blend'] = 'additive'
            sl['color'] = 'ffffff00'
        slots.append(sl)

    (HERE / 'out/rig_static.json').write_text(
        json.dumps(dict(bones=bones, slots=slots, attachments=attachments, page=[PW, PH], mesh=mesh)),
        encoding='utf-8',
    )
    print(
        f'Built atlas {PW}x{PH}: bones={len(bones)}, slots={len(slots)}, '
        f'verts={sum(len(m["world"]) for m in mesh.values())}, '
        f'tris={sum(len(m["tris"]) // 3 for m in mesh.values())}'
    )


def load_rig():
    rig = json.loads((HERE / 'out/rig_static.json').read_text('utf-8'))
    return rig, Skel(rig['bones'])


def reduce_keys(times, vals, eps):
    keep = [0]
    i = 0
    N = len(times)
    while i < N - 1:
        j = i + 2
        while j < N:
            ok = True
            t0, t1 = times[i], times[j]
            for m in range(i + 1, j):
                u = (times[m] - t0) / (t1 - t0)
                for q in range(len(vals[0])):
                    if abs(vals[i][q] + (vals[j][q] - vals[i][q]) * u - vals[m][q]) > eps[q]:
                        ok = False
                        break
                if not ok:
                    break
            if not ok:
                break
            j += 1
        i = j - 1
        keep.append(i)
    # Preserve exact start of any dead-still constant tail plateau (0.000px settle jitter!)
    tail = N - 1
    while tail > 0 and all(abs(vals[tail - 1][q] - vals[N - 1][q]) <= 1e-9 for q in range(len(vals[0]))):
        tail -= 1
    if tail < N - 1 and tail not in keep:
        keep = [k for k in keep if k < tail] + [tail, N - 1]
    return keep


def hexcol(r, g, b, a):
    return ''.join(f'{int(round(clamp(v) * 255)):02x}' for v in (r, g, b, a))


def simulate(sk, A, name, dur, loop):
    n = int(math.ceil(dur * FPS - 1e-9))
    dt = 1.0 / FPS
    out = []
    post = getattr(R, 'post', None)
    # Note: evaluate t = dur directly on the last frame (do NOT blindly overwrite with out[0]!)
    # so 90-deg rotationally symmetric gears can complete continuous +/-90 deg ticks across a loop
    # while all periodic body/pendulum/chain/lid bones naturally close to exact 0.000px!
    for k in range(n + 1):
        tt = min(k * dt, dur)
        f = A.FUNCS[name](tt)
        P = Pose(f.P)
        if post:
            post(P, sk.world(P), f, sk)
        t_out = round(dur, 5) if k == n else round(tt, 5)
        slot_rgba = {s: tuple(c) for s, c in f.extra.get('slot_rgba', {}).items()}
        slot_att = dict(f.extra.get('slot_att', {}))
        out.append({
            't': t_out,
            'pose': dict(P),
            'glow': {g: clamp(f.glow.get(g, 0.0)) for g in GLOW_OF},
            'tint': tuple(f.tint),
            'slot_rgba': slot_rgba,
            'slot_att': slot_att,
        })
    return out


def build_anim(sk, rig, frames, glow_alpha):
    times = [f['t'] for f in frames]
    bones = {}
    for b in sk.idx:
        def _p(f):
            v = f['pose'].get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            return v if len(v) == 7 else (v[0], v[1], v[2], v[3], v[4], 0.0, 0.0)

        vals7 = [_p(f) for f in frames]
        rot = [(v[0],) for v in vals7]
        tr = [(v[1], v[2]) for v in vals7]
        sc = [(v[3], v[4]) for v in vals7]
        sh = [(v[5], v[6]) for v in vals7]
        tl = {}
        if any(abs(v[0]) > 1e-3 for v in rot):
            ks = reduce_keys(times, rot, (0.015,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in tr):
            ks = reduce_keys(times, tr, (0.03, 0.03))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 2), 'y': round(tr[k][1], 2)} for k in ks]
        if any(abs(v[0] - 1.0) > 1e-4 or abs(v[1] - 1.0) > 1e-4 for v in sc):
            ks = reduce_keys(times, sc, (0.0006, 0.0006))
            tl['scale'] = [{'time': round(times[k], 4), 'x': round(sc[k][0], 4), 'y': round(sc[k][1], 4)} for k in ks]
        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in sh):
            ks = reduce_keys(times, sh, (0.02, 0.02))
            tl['shear'] = [{'time': round(times[k], 4), 'x': round(sh[k][0], 3), 'y': round(sh[k][1], 3)} for k in ks]
        if tl:
            for arr in tl.values():
                if arr[0]['time'] == 0:
                    del arr[0]['time']
            bones[b] = tl

    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    null_at_setup = set(getattr(R, 'NULL_ATTACHMENT_AT_SETUP', ()))
    swapped_slots = set(getattr(R, 'ATTACHMENT_SWAPPED_SLOTS', ())) | null_at_setup
    force_rgba = set(getattr(R, 'FORCE_RGBA_SLOTS', ())) | hidden_at_rest
    slots = {}
    for g in GLOW_OF:
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(g, (1.0, 1.0, 1.0, 1.0))
            a = clamp(glow_alpha * f['glow'].get(g, 0.0) * gt[3] * ov[3])
            vals.append((clamp(ov[0]), clamp(ov[1]), clamp(ov[2]), a))
        ks = reduce_keys(times, vals, (0.006,) * 4)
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
        if sname in force_rgba or any(any(abs(c - 1.0) > 1e-3 for c in v) for v in vals):
            ks = reduce_keys(times, vals, (0.004,) * 4)
            rgba_keys = []
            for idx_i, k in enumerate(ks):
                entry = {'time': round(times[k], 4), 'color': hexcol(*vals[k])}
                # Use native Spine 4.2 stepped interpolation on 1-frame binary opacity swaps (e.g., 3D hunter lid!)
                if idx_i + 1 < len(ks):
                    k_next = ks[idx_i + 1]
                    if k_next == k + 1 and abs(vals[k_next][3] - vals[k][3]) > 0.5:
                        entry['curve'] = 'stepped'
                rgba_keys.append(entry)
            slots.setdefault(sname, {})['rgba'] = rgba_keys

        has_att_key = sname in swapped_slots or any(sname in f['slot_att'] for f in frames)
        if has_att_key:
            default_att = None if sname in null_at_setup else sname
            att_seq = [f['slot_att'].get(sname, default_att) for f in frames]
            att_keys = []
            prev = object()
            for idx_k, aval in enumerate(att_seq):
                if idx_k == 0 or aval != prev:
                    entry = {'time': round(times[idx_k], 4), 'name': aval}
                    att_keys.append(entry)
                    prev = aval
            slots.setdefault(sname, {})['attachment'] = att_keys

    for sl in slots.values():
        for arr in sl.values():
            if arr and arr[0].get('time') == 0:
                del arr[0]['time']
    return {'bones': bones, 'slots': slots}


def export():
    rig, sk = load_rig()
    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    null_at_setup = set(getattr(R, 'NULL_ATTACHMENT_AT_SETUP', ()))
    additive_slots = set(getattr(R, 'ADDITIVE_SLOTS', ()))
    for sl in rig['slots']:
        if sl['name'] in additive_slots:
            sl['blend'] = 'additive'
        if sl['name'] in hidden_at_rest:
            sl['color'] = 'ffffff00'
        if sl['name'] in null_at_setup:
            sl.pop('attachment', None)

    A = importlib.import_module('anims')
    ga = getattr(R, 'GLOW_ALPHA', 0.90)
    anim_json = {}
    allframes = {}
    for name, (dur, loop) in A.ANIMS.items():
        fr = simulate(sk, A, name, dur, loop)
        allframes[name] = fr
        anim_json[name] = build_anim(sk, rig, fr, ga)

    bones = []
    for b in rig['bones']:
        e = {'name': b['name']}
        if b['parent']:
            e['parent'] = b['parent']
        lx, ly = sk.local[b['name']]
        if abs(lx) > 1e-6:
            e['x'] = round(lx, 2)
        if abs(ly) > 1e-6:
            e['y'] = round(ly, 2)
        bones.append(e)

    exclude_bounds = hidden_at_rest | null_at_setup
    allw = np.array([
        S(p)
        for sname, m in rig['mesh'].items()
        if sname not in exclude_bounds
        for p in m['world']
    ])
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)

    all_event_names = sorted({ev for evs in A.EVENTS.values() for ev, _ in evs})
    for clip, evs in A.EVENTS.items():
        anim_json[clip]['events'] = [{'time': t, 'name': ev} for ev, t in evs]

    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '30',
            'spine': '4.2.0',
            'x': round(float(x0), 2),
            'y': round(float(y0), 2),
            'width': round(float(x1 - x0), 2),
            'height': round(float(y1 - y0), 2),
            'images': './',
            'audio': '',
        },
        'bones': bones,
        'slots': rig['slots'],
        'skins': [{'name': 'default', 'attachments': rig['attachments']}],
        'events': {ev: {} for ev in all_event_names},
        'animations': anim_json,
    }
    (HERE / f'out/{NAME}.json').write_text(json.dumps(skel, separators=(',', ':')), encoding='utf-8')
    with open(HERE / 'out/frames.pkl', 'wb') as fh:
        pickle.dump(allframes, fh)
    print(
        f'Exported Spine 4.2 JSON: bounds=({x0:.1f},{y0:.1f})..({x1:.1f},{y1:.1f}) '
        f'size={x1 - x0:.1f}x{y1 - y0:.1f}, clips={ {k: len(v) for k, v in allframes.items()} }'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
