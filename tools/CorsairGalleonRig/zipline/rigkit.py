"""Standalone Spine 4.2 (4.2.43) Rig Builder, Atlas Packer & Exporter.

Supports:
- Supersampled RGBA8888 POT atlas (<= 1024x1024, 4px pad + RGB alpha bleed) mapped cleanly to exact
  Godot 1:1 target pixels via WORLD_SCALE
- 2.5D perspective wheel planes via BONE_SETUP (rot_deg, sx, sy, shx_deg, shy_deg)
- Continuous multi-turn wheel rotation on looping clips (preserves r_end = r_start + 360*k at t=dur!)
- 7-tuple (r, dx, dy, sx, sy, shx, shy) Spine 4.2 timelines
- Additive blend slots, HIDDEN_AT_REST & FORCE_RGBA_SLOTS
"""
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
WORLD_SCALE = float(getattr(R, 'WORLD_SCALE', 1.0))
SPINE_VERSION = str(getattr(R, 'SPINE_VERSION', '4.2.43'))
GLOW_OF = getattr(R, 'GLOW_OF', {})
SLOT_ATTACHMENTS = getattr(R, 'SLOT_ATTACHMENTS', {})
BONE_SETUP = getattr(R, 'BONE_SETUP', {})  # bone -> (rot_deg, sx, sy, shx_deg, shy_deg)
FPS = 60


def S(p: tuple[float, float]) -> tuple[float, float]:
    """Convert source-canvas (Y-down) point to Spine 4.2 world coords (Y-up, Godot 1:1 px)."""
    return (
        round((float(p[0]) - ORIGIN[0]) * WORLD_SCALE, 4),
        round((ORIGIN[1] - float(p[1])) * WORLD_SCALE, 4),
    )


def bone_list() -> list[dict]:
    out = []
    for n, p, pos in R.BONES:
        rot, sx, sy, shx, shy = BONE_SETUP.get(n, (0.0, 1.0, 1.0, 0.0, 0.0))
        out.append(dict(
            name=n,
            parent=p,
            pos=tuple(float(v) for v in pos),
            rot=float(rot),
            sx=float(sx),
            sy=float(sy),
            shx=float(shx),
            shy=float(shy),
        ))
    return out


class Skel:
    def __init__(self, bones: list[dict]):
        self.bones = bones
        self.idx = {b['name']: i for i, b in enumerate(bones)}
        self.setup = {b['name']: S(b['pos']) for b in bones}
        self.setup_xform = {
            b['name']: (
                float(b.get('rot', 0.0)),
                float(b.get('sx', 1.0)),
                float(b.get('sy', 1.0)),
                float(b.get('shx', 0.0)),
                float(b.get('shy', 0.0)),
            )
            for b in bones
        }
        self.parent = {b['name']: b['parent'] for b in bones}
        self.local = {}
        for b in bones:
            p = b['parent']
            sp = self.setup[b['name']]
            self.local[b['name']] = sp if p is None else (
                round(sp[0] - self.setup[p][0], 4),
                round(sp[1] - self.setup[p][1], 4),
            )

    def world(self, pose: dict) -> dict[str, np.ndarray]:
        W = {}
        for b in self.bones:
            n = b['name']
            val = pose.get(n, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            if len(val) == 5:
                r, dx, dy, sx, sy = val
                shx = shy = 0.0
            else:
                r, dx, dy, sx, sy, shx, shy = val
            brot, bsx, bsy, bshx, bshy = self.setup_xform[n]
            r_eff = brot + r
            sx_eff = bsx * sx
            sy_eff = bsy * sy
            shx_eff = bshx + shx
            shy_eff = bshy + shy
            lx, ly = self.local[n]
            ax = math.radians(r_eff + shx_eff)
            ay = math.radians(r_eff + 90.0 + shy_eff)
            M = np.array([
                [math.cos(ax) * sx_eff, math.cos(ay) * sy_eff, lx + dx],
                [math.sin(ax) * sx_eff, math.sin(ay) * sy_eff, ly + dy],
                [0.0, 0.0, 1.0],
            ], dtype=np.float64)
            W[n] = M if b['parent'] is None else W[b['parent']] @ M
        return W


def slot_order_with_glows() -> list[str]:
    slot_list: list[str] = []
    for n in R.ORDER:
        slot_list.append(n)
        for g, base in GLOW_OF.items():
            if base == n:
                slot_list.append(g)
    slot_list += [g for g in GLOW_OF if g not in slot_list]
    return slot_list


def all_attachment_names() -> list[str]:
    names: list[str] = []
    for s in slot_order_with_glows():
        for att in SLOT_ATTACHMENTS.get(s, [s]):
            if att not in names:
                names.append(att)
    return names


def build() -> None:
    os.makedirs(HERE / 'out', exist_ok=True)
    meta = json.loads((HERE / 'parts/meta.json').read_text('utf-8'))
    bones = bone_list()
    bidx = {b['name']: i for i, b in enumerate(bones)}
    bpos = {b['name']: b['pos'] for b in bones}

    att_names = all_attachment_names()
    imgs = {}
    for n in att_names:
        imgs[n] = Image.open(HERE / f'parts/{n}.png').convert('RGBA')

    PAD = 5  # >= 4px pad + 5-pass RGB bleed prevents linear-filter atlas haloing

    def pack(PW: int, PH: int):
        rects = {}
        x = y = shelf = 0
        for n in sorted(imgs, key=lambda k: (-imgs[k].height, -imgs[k].width)):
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

    PW = PH = 1024
    rects = None
    for cand_w, cand_h in [(512, 512), (1024, 512), (512, 1024), (1024, 1024)]:
        rects = pack(cand_w, cand_h)
        if rects is not None:
            PW, PH = cand_w, cand_h
            break
    assert rects is not None, 'Failed to pack atlas into <= 1024x1024 POT!'

    # Straight-alpha RGBA atlas with clean RGB bleed into transparent border pixels
    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for n, (x, y) in rects.items():
        page.paste(imgs[n], (x, y))
    P = np.array(page, dtype=np.float32)
    known = P[..., 3] > 0
    col = P[..., :3].copy()
    for _ in range(PAD):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & (~known)
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    P[..., :3] = col
    Image.fromarray(np.clip(P, 0, 255).astype(np.uint8), 'RGBA').save(
        HERE / f'out/{NAME}.png', optimize=True
    )

    atlas = [
        f'{NAME}.png',
        f'size: {PW},{PH}',
        'format: RGBA8888',
        'filter: Linear,Linear',
        'repeat: none',
    ]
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

    def grid_mesh(n: str, spacing_px: int):
        al = np.array(imgs[n])[..., 3]
        h, w = al.shape
        xs = sorted(set([int(v) for v in np.arange(0, w, spacing_px)] + [w]))
        ys = sorted(set([int(v) for v in np.arange(0, h, spacing_px)] + [h]))
        occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
        vid = {}
        verts = []
        tris = []

        def V(i: int, j: int) -> int:
            if (i, j) not in vid:
                vid[(i, j)] = len(verts)
                verts.append((xs[i], ys[j]))
            return vid[(i, j)]

        for j in range(len(ys) - 1):
            for i in range(len(xs) - 1):
                if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                    a, b, c, d = V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1)
                    tris += [a, b, c, a, c, d]
        verts_arr = np.array(verts, dtype=float)
        uvs = np.stack([verts_arr[:, 0] / w, verts_arr[:, 1] / h], axis=1)
        # Map normalized UVs back to exact source-canvas coordinates (supports supersampled PNGs!)
        mx, my, mw, mh = float(meta[n]['x']), float(meta[n]['y']), float(meta[n]['w']), float(meta[n]['h'])
        world = np.stack([mx + uvs[:, 0] * mw, my + uvs[:, 1] * mh], axis=1)
        return world, uvs, tris

    def spine_vertices(world: np.ndarray, wts: list) -> list:
        out = []
        for p, wl in zip(world, wts):
            sp = S((p[0], p[1]))
            out.append(len(wl))
            for b, w in wl:
                bp = S(bpos[b])
                out += [bidx[b], round(sp[0] - bp[0], 3), round(sp[1] - bp[1], 3), round(float(w), 4)]
        return out

    slot_list = slot_order_with_glows()
    attachments = {}
    slots = []
    mesh = {}
    additive_slots = set(getattr(R, 'ADDITIVE_SLOTS', ()))
    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    for sname in slot_list:
        base = GLOW_OF.get(sname, sname)
        slot_atts = SLOT_ATTACHMENTS.get(sname, [sname])
        attachments[sname] = {}
        for att in slot_atts:
            world, uvs, tris = grid_mesh(att, int(SPC.get(att, 24)))
            wts = R.weights(sname if sname in GLOW_OF else base, world)
            mesh[att] = dict(world=world.tolist(), uvs=uvs.tolist(), tris=tris, wts=wts)
            attachments[sname][att] = {
                'type': 'mesh',
                'uvs': [round(float(v), 5) for v in uvs.flatten()],
                'triangles': tris,
                'vertices': spine_vertices(world, wts),
                'hull': 0,
                'width': round(float(meta[att]['w']) * WORLD_SCALE, 2),
                'height': round(float(meta[att]['h']) * WORLD_SCALE, 2),
            }
        sl = {'name': sname, 'bone': R.SKIN[base][0][0], 'attachment': slot_atts[0]}
        if sname in GLOW_OF or sname in additive_slots:
            sl['blend'] = 'additive'
        if sname in GLOW_OF or sname in hidden_at_rest:
            sl['color'] = 'ffffff00'
        slots.append(sl)

    (HERE / 'out/rig_static.json').write_text(
        json.dumps(dict(bones=bones, slots=slots, attachments=attachments, page=[PW, PH], mesh=mesh)),
        encoding='utf-8',
    )
    print(
        f'[{NAME}] Built POT atlas {PW}x{PH}: bones={len(bones)}, slots={len(slots)}, '
        f'attachments={len(mesh)}, verts={sum(len(m["world"]) for m in mesh.values())}, '
        f'tris={sum(len(m["tris"]) // 3 for m in mesh.values())}'
    )


def load_rig():
    rig = json.loads((HERE / 'out/rig_static.json').read_text('utf-8'))
    return rig, Skel(rig['bones'])


def reduce_keys(times: list[float], vals: list[tuple[float, ...]], eps: tuple[float, ...]) -> list[int]:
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
    return keep


def hexcol(r: float, g: float, b: float, a: float) -> str:
    return ''.join(f'{int(round(clamp(v) * 255)):02x}' for v in (r, g, b, a))


def simulate(sk: Skel, A, name: str, dur: float, loop: bool) -> list[dict]:
    n = int(math.ceil(dur * FPS - 1e-9))
    dt = 1.0 / FPS
    out = []
    post = getattr(R, 'post', None)
    for k in range(n + 1):
        tt = dur if k == n else min(k * dt, dur)
        f = A.FUNCS[name](tt)
        P = Pose(f.P)
        if post:
            post(P, sk.world(P), f, sk)
        t_out = round(dur, 5) if k == n else round(min(k * dt, dur), 5)
        slot_rgba = {s: tuple(float(c) for c in col) for s, col in f.extra.get('slot_rgba', {}).items()}
        slot_att = dict(f.extra.get('slot_att', {}))
        out.append({
            't': t_out,
            'pose': dict(P),
            'glow': {g: clamp(f.glow.get(g, 0.0)) for g in GLOW_OF},
            'tint': tuple(float(v) for v in f.tint),
            'slot_rgba': slot_rgba,
            'slot_att': slot_att,
        })
    if loop:
        # Snap end frame to exact start frame, EXCEPT preserve exact 360*k wheel revolutions
        # so Spine 4.2 RotateTimeline spins continuously without snapping backward on last tick!
        f0 = out[0]
        fe = out[-1]
        snapped_pose = dict(f0['pose'])
        ident = (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
        for b in set(f0['pose'].keys()) | set(fe['pose'].keys()):
            v0 = f0['pose'].get(b, ident)
            ve = fe['pose'].get(b, ident)
            turns = round((ve[0] - v0[0]) / 360.0)
            if turns != 0 and abs((ve[0] - v0[0]) - turns * 360.0) < 2.0:
                snapped_pose[b] = (v0[0] + turns * 360.0, v0[1], v0[2], v0[3], v0[4], v0[5], v0[6])
        out[-1] = {
            't': round(dur, 5),
            'pose': snapped_pose,
            'glow': dict(f0['glow']),
            'tint': tuple(f0['tint']),
            'slot_rgba': dict(f0['slot_rgba']),
            'slot_att': dict(f0['slot_att']),
        }
    return out


def build_anim(sk: Skel, rig: dict, frames: list[dict], glow_alpha: float) -> dict:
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
            ks = reduce_keys(times, rot, (0.025,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-4 or abs(v[1]) > 1e-4 for v in tr):
            ks = reduce_keys(times, tr, (0.008, 0.008))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 3), 'y': round(tr[k][1], 3)} for k in ks]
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

    for s in rig['slots']:
        sname = s['name']
        if sname in GLOW_OF:
            vals = []
            for f in frames:
                gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
                ov = f['slot_rgba'].get(sname, (1.0, 1.0, 1.0, 1.0))
                a = clamp(glow_alpha * f['glow'].get(sname, 0.0) * gt[3] * ov[3])
                vals.append((clamp(ov[0]), clamp(ov[1]), clamp(ov[2]), a))
            ks = reduce_keys(times, vals, (0.006,) * 4)
            slots[sname] = {'rgba': [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]}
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
            ks = reduce_keys(times, vals, (0.005,) * 4)
            slots.setdefault(sname, {})['rgba'] = [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]

        has_att_key = sname in swapped_slots or any(sname in f['slot_att'] for f in frames)
        if has_att_key:
            default_att = None if sname in null_at_setup else SLOT_ATTACHMENTS.get(sname, [sname])[0]
            att_seq = [f['slot_att'].get(sname, default_att) for f in frames]
            att_keys = []
            prev = object()
            for idx_k, aval in enumerate(att_seq):
                if idx_k == 0 or aval != prev:
                    att_keys.append({'time': round(times[idx_k], 4), 'name': aval})
                    prev = aval
            slots.setdefault(sname, {})['attachment'] = att_keys

    for sl in slots.values():
        for arr in sl.values():
            if arr and arr[0].get('time') == 0:
                del arr[0]['time']
    return {'bones': bones, 'slots': slots}


def export() -> None:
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
            e['x'] = round(lx, 3)
        if abs(ly) > 1e-6:
            e['y'] = round(ly, 3)
        brot, bsx, bsy, bshx, bshy = sk.setup_xform[b['name']]
        if abs(brot) > 1e-4:
            e['rotation'] = round(brot, 3)
        if abs(bsx - 1.0) > 1e-5:
            e['scaleX'] = round(bsx, 4)
        if abs(bsy - 1.0) > 1e-5:
            e['scaleY'] = round(bsy, 4)
        if abs(bshx) > 1e-4:
            e['shearX'] = round(bshx, 3)
        if abs(bshy) > 1e-4:
            e['shearY'] = round(bshy, 3)
        bones.append(e)

    exclude_bounds = hidden_at_rest | null_at_setup | set(GLOW_OF) | {'ground_shadow'} | set(getattr(R, 'EXCLUDE_BOUNDS', ()))
    W_rest = sk.world({})
    allw_pts = []
    for att_name, m in rig['mesh'].items():
        if att_name in exclude_bounds:
            continue
        for p, wl in zip(m['world'], m['wts']):
            sp = S((p[0], p[1]))
            wx = wy = 0.0
            for bn, w in wl:
                bp = sk.setup[bn]
                M = W_rest[bn]
                lx_v, ly_v = sp[0] - bp[0], sp[1] - bp[1]
                wx += w * (M[0, 0] * lx_v + M[0, 1] * ly_v + M[0, 2])
                wy += w * (M[1, 0] * lx_v + M[1, 1] * ly_v + M[1, 2])
            allw_pts.append((wx, wy))
    allw = np.array(allw_pts, dtype=float)
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)

    all_event_names = sorted({ev for evs in A.EVENTS.values() for ev, _ in evs})
    for clip, evs in A.EVENTS.items():
        anim_json[clip]['events'] = [{'time': round(float(t), 4), 'name': ev} for ev, t in evs]

    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '42',
            'spine': SPINE_VERSION,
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
        f'[{NAME}] Exported Spine {SPINE_VERSION} JSON: '
        f'bounds=({x0:.2f},{y0:.2f})..({x1:.2f},{y1:.2f}) '
        f'size={x1 - x0:.2f}x{y1 - y0:.2f} px, clips={len(allframes)}, events={all_event_names}'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
