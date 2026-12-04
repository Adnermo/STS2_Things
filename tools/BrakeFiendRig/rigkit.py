"""Spine 4.2 Rig Builder, Atlas Packer & 240Hz Second-Order Spring-Pendulum Physics Exporter for ThingsBrakeFiend.

Upgrades for BrakeFiend:
- Setup-pose bone scale support (`BONE_SETUP_SCALE` -> `wheel_plane` `scaleX = 0.822` for wobble-free 3/4 360° wheel spin!).
- Strict Track 0 vs Track 1 isolation:
  * Track 0 clips NEVER emit timelines for `TRACK1_BONES` (`gauge_needle`) or `TRACK1_SLOTS` (`alarm_glow`).
  * Track 1 clips (`gauge_0..gauge_5`) ONLY emit timelines for `TRACK1_BONES` & `TRACK1_SLOTS` (skipping `CHAINS` physics!).
- Seamless multi-turn continuous rotation loop closure (e.g., `brake_wheel` spinning -360° or -720° per loop without snapping!).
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
GLOW_OF = getattr(R, 'GLOW_OF', {})
CHAINS = getattr(R, 'CHAINS', {})
TRACK1_CLIPS = set(getattr(R, 'TRACK1_CLIPS', ()))
TRACK1_BONES = set(getattr(R, 'TRACK1_BONES', ()))
TRACK1_SLOTS = set(getattr(R, 'TRACK1_SLOTS', ()))
BONE_SETUP_SCALE = dict(getattr(R, 'BONE_SETUP_SCALE', {}))
FPS = 60
TAU = 2.0 * math.pi


def S(p):
    return (round(p[0] - ORIGIN[0], 2), round(ORIGIN[1] - p[1], 2))


def _ang(v):
    return math.atan2(v[1], v[0])


def _wrap(x):
    return (x + 180.0) % 360.0 - 180.0


def bone_list():
    out = []
    for n, p, pos in R.BONES:
        sc = BONE_SETUP_SCALE.get(n, (1.0, 1.0))
        out.append(dict(name=n, parent=p, pos=tuple(pos), sx=float(sc[0]), sy=float(sc[1])))
    return out


class Skel:
    def __init__(self, bones):
        self.bones = bones
        self.idx = {b['name']: i for i, b in enumerate(bones)}
        self.setup = {b['name']: S(b['pos']) for b in bones}
        self.setup_scale = {b['name']: (float(b.get('sx', 1.0)), float(b.get('sy', 1.0))) for b in bones}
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
            bsx, bsy = self.setup_scale[n]
            sx_eff = sx * bsx
            sy_eff = sy * bsy
            lx, ly = self.local[n]
            ax = math.radians(r + shx)
            ay = math.radians(r + 90.0 + shy)
            M = np.array([
                [math.cos(ax) * sx_eff, math.cos(ay) * sy_eff, lx + dx],
                [math.sin(ax) * sx_eff, math.sin(ay) * sy_eff, ly + dy],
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

    GS = getattr(R, 'GLOW_SCALE', 1.0)
    imgs = {}
    for n in R.ORDER + list(GLOW_OF):
        im = Image.open(HERE / f'parts/{n}.png').convert('RGBA')
        if n in GLOW_OF and abs(GS - 1.0) > 1e-4 and n not in getattr(R, 'NOSCALE', ()):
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
        world, uvs, tris = grid_mesh(n, SPC.get(n, 24))
        wts = R.weights(base, world)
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
        sl = {'name': n, 'bone': R.SKIN[base][0][0], 'attachment': n}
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
    return keep


def hexcol(r, g, b, a):
    return ''.join(f'{int(round(clamp(v) * 255)):02x}' for v in (r, g, b, a))


def simulate(sk, A, name, dur, loop):
    """60Hz sampler with 240Hz substepped second-order spring-pendulum physics (`CHAINS`).
    Track 1 overlay clips (`gauge_0..gauge_5`) skip `CHAINS` physics completely!
    Looping clips preserve continuous multi-turn spins (e.g. `brake_wheel` -360° / -720°) on exact loop closure!"""
    is_track1 = name in TRACK1_CLIPS
    n = int(math.ceil(dur * FPS - 1e-9))
    sub = 1 if is_track1 else 4
    dt = 1.0 / (FPS * sub)
    warm = 0 if is_track1 else (2 if loop else 0)
    total = (warm + 1) * n * sub if loop else n * sub
    cb = [b for c in CHAINS.values() for b in c['bones']]
    state = {b: [0.0, 0.0] for b in cb}
    prev = {}
    out = []
    post = getattr(R, 'post', None)

    for k in range(total + 1):
        if loop and k == total:
            # Evaluate at `dur` (not 0.0!) so continuous multi-turn angles like -360° / -720° land cleanly at dur!
            tt = dur
        elif loop:
            tt = (k * dt) % dur
        else:
            tt = min(k * dt, dur)
        f = A.FUNCS[name](tt)
        P = Pose(f.P)

        if CHAINS and not is_track1:
            W = sk.world(P)
            smix = float(f.extra.get('spring_mix', 1.0))
            for cname, c in CHAINS.items():
                bones_c = c['bones']
                b0 = bones_c[0]
                host = sk.parent[b0]
                M = W[host]
                base = (M @ np.array([*sk.local[b0], 1.0]))[:2]
                hang = math.degrees(_ang(M[:2, 0]))
                if cname in prev:
                    pb, pv, ph, pw = prev[cname]
                    vel = (base - pb) / dt
                    acc = (vel - pv) / dt
                    om_h = _wrap(hang - ph) / dt
                    al_h = (om_h - pw) / dt
                else:
                    vel = np.zeros(2)
                    acc = np.zeros(2)
                    om_h = 0.0
                    al_h = 0.0
                if k == 0 or (not loop and k == 1):
                    acc = np.zeros(2)
                    al_h = 0.0
                acc_norm = float(np.linalg.norm(acc))
                if acc_norm > 6000.0:
                    acc = acc * (6000.0 / acc_norm)
                al_h = max(-4000.0, min(4000.0, al_h))
                prev[cname] = (base, vel, hang, om_h)

                gmix = float(c.get('gravity_mix', 0.0))
                clamp_deg = float(c.get('clamp', 32.0))
                gain = float(c.get('gain', 0.012))
                rgain = float(c.get('rgain', 0.008))
                taper = float(c.get('taper', 0.08))
                if c.get('mode', 'pendulum') == 'pendulum':
                    drive = -acc[0]
                else:
                    v_ref = sk.local[bones_c[1]] if len(bones_c) > 1 else (0.0, -1.0)
                    d = M[:2, :2] @ np.array(v_ref, float)
                    d = d / (np.linalg.norm(d) + 1e-9)
                    drive = -(d[0] * acc[1] - d[1] * acc[0])

                for j, b in enumerate(bones_c):
                    w0 = TAU * float(c['freq']) * (1.0 - taper * j)
                    zeta = float(c['zeta'])
                    th, om = state[b]
                    eq = (-gmix * hang if j == 0 else 0.0) + float(f.bias.get(b, 0.0))
                    a_acc = (
                        -w0 * w0 * (th - eq)
                        - 2.0 * zeta * w0 * om
                        + gain * (1.0 + 0.55 * j) * drive
                        - rgain * (1.0 + 0.35 * j) * al_h
                    )
                    om += a_acc * dt
                    th += om * dt
                    state[b] = [th, om]
                    applied = clamp_deg * math.tanh((th * smix) / max(clamp_deg, 1e-3))
                    P.add(b, r=applied)

        if post and not is_track1:
            post(P, sk.world(P), f, sk)

        if k >= warm * n * sub and (k - warm * n * sub) % sub == 0:
            step_idx = (k - warm * n * sub) // sub
            t_out = round(dur, 5) if (loop and step_idx == n) else round(min(step_idx / FPS, dur), 5)
            slot_rgba = {s: tuple(col) for s, col in f.extra.get('slot_rgba', {}).items()}
            slot_att = dict(f.extra.get('slot_att', {}))
            out.append({
                't': t_out,
                'pose': dict(P),
                'glow': {g: clamp(f.glow.get(g, 0.0)) for g in GLOW_OF},
                'tint': tuple(f.tint),
                'slot_rgba': slot_rgba,
                'slot_att': slot_att,
            })

    if loop:
        # Preserve exact multi-turn continuous rotation (e.g. -360°, -720°) while closing every other channel to exact out[0]!
        p0 = dict(out[0]['pose'])
        p_end = out[-1]['pose']
        for b, v0 in list(p0.items()):
            if b in p_end:
                turns = round((p_end[b][0] - v0[0]) / 360.0)
                if turns != 0:
                    p0[b] = (v0[0] + 360.0 * turns,) + v0[1:]
        for b, vend in p_end.items():
            if b not in p0:
                turns = round(vend[0] / 360.0)
                if turns != 0:
                    p0[b] = (360.0 * turns, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)
        out[-1] = dict(out[0], t=round(dur, 5), pose=p0)
    return out


def build_anim(sk, rig, frames, glow_alpha, clip_name: str):
    """Build Spine 4.2 animation timelines with strict Track 0 / Track 1 channel ownership."""
    is_track1 = clip_name in TRACK1_CLIPS
    times = [f['t'] for f in frames]
    bones = {}
    for b in sk.idx:
        if is_track1 and b not in TRACK1_BONES:
            continue
        if (not is_track1) and b in TRACK1_BONES:
            continue

        def _p(f):
            v = f['pose'].get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            return v if len(v) == 7 else (v[0], v[1], v[2], v[3], v[4], 0.0, 0.0)

        vals7 = [_p(f) for f in frames]
        rot = [(v[0],) for v in vals7]
        tr = [(v[1], v[2]) for v in vals7]
        sc = [(v[3], v[4]) for v in vals7]
        sh = [(v[5], v[6]) for v in vals7]
        tl = {}
        if is_track1 or any(abs(v[0]) > 1e-3 for v in rot):
            ks = reduce_keys(times, rot, (0.018,))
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
        if is_track1 and g not in TRACK1_SLOTS:
            continue
        if (not is_track1) and g in TRACK1_SLOTS:
            continue
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(g, (1.0, 1.0, 1.0, 1.0))
            a = clamp(glow_alpha * f['glow'].get(g, 0.0) * gt[3] * ov[3])
            vals.append((clamp(ov[0]), clamp(ov[1]), clamp(ov[2]), a))
        ks = reduce_keys(times, vals, (0.006,) * 4)
        slots[g] = {'rgba': [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]}

    if not is_track1:
        for s in rig['slots']:
            sname = s['name']
            if sname in GLOW_OF or sname in TRACK1_SLOTS:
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
                slots.setdefault(sname, {})['rgba'] = [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]

            has_att_key = sname in swapped_slots or any(sname in f['slot_att'] for f in frames)
            if has_att_key:
                default_att = None if sname in null_at_setup else sname
                att_seq = [f['slot_att'].get(sname, default_att) for f in frames]
                att_keys = []
                prev_att = object()
                for idx_k, aval in enumerate(att_seq):
                    if idx_k == 0 or aval != prev_att:
                        att_keys.append({'time': round(times[idx_k], 4), 'name': aval})
                        prev_att = aval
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
    ga = getattr(R, 'GLOW_ALPHA', 0.96)
    anim_json = {}
    allframes = {}
    for name, (dur, loop) in A.ANIMS.items():
        fr = simulate(sk, A, name, dur, loop)
        allframes[name] = fr
        anim_json[name] = build_anim(sk, rig, fr, ga, clip_name=name)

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
        bsx, bsy = sk.setup_scale[b['name']]
        if abs(bsx - 1.0) > 1e-5:
            e['scaleX'] = round(bsx, 4)
        if abs(bsy - 1.0) > 1e-5:
            e['scaleY'] = round(bsy, 4)
        bones.append(e)

    exclude_bounds = hidden_at_rest | null_at_setup
    W_rest = sk.world({})
    allw = []
    for sname, m in rig['mesh'].items():
        if sname in exclude_bounds:
            continue
        for p, wl in zip(m['world'], m['wts']):
            sp = S(p)
            wx = wy = 0.0
            for b, w in wl:
                bp = sk.setup[b]
                M = W_rest[b]
                lx, ly = sp[0] - bp[0], sp[1] - bp[1]
                wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
                wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
            allw.append((wx, wy))
    allw = np.array(allw)
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)

    all_event_names = sorted({ev for evs in A.EVENTS.values() for ev, _ in evs})
    for clip, evs in A.EVENTS.items():
        anim_json[clip]['events'] = [{'time': t, 'name': ev} for ev, t in evs]

    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '22',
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
        f'size={x1 - x0:.1f}x{y1 - y0:.1f}, clips={len(allframes)}'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
