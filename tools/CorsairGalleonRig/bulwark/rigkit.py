"""Standalone Spine 4.2.43 Rig Builder, POT <=1024 Atlas Packer & Exporter.

Supports:
- Source-canvas coordinates scaled by R.SKEL_SCALE into 1:1 Godot pixel Spine world units
- Adaptive supersampled atlas packing strictly <= 1024x1024 POT with >=4px pad + RGB alpha bleed
- 7-tuple (r, dx, dy, sx, sy, shx, shy) Spine 4.2 timelines (continuous unwrapped rotation for spinning wheels!)
- Straight-alpha RGBA8888 atlas output
- Additive blend slots, HIDDEN_AT_REST, FORCE_RGBA_SLOTS, NULL_ATTACHMENT_AT_SETUP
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
SKEL_SCALE = float(getattr(R, 'SKEL_SCALE', 1.0))
SPINE_VERSION = getattr(R, 'SPINE_VERSION', '4.2.43')
GLOW_OF = getattr(R, 'GLOW_OF', {})
SLOT_ATTACHMENTS = getattr(R, 'SLOT_ATTACHMENTS', {})
BONE_SETUP = getattr(R, 'BONE_SETUP', {})  # bone -> (rot_deg, sx, sy, shx_deg, shy_deg)
MAX_ATLAS_DIM = int(getattr(R, 'MAX_ATLAS_DIM', 1024))
FPS = 60


def S(p: tuple[float, float]) -> tuple[float, float]:
    """Convert source-canvas (x, y) to Spine Y-up world pixels (at Godot scale=1)."""
    return (
        round((float(p[0]) - ORIGIN[0]) * SKEL_SCALE, 3),
        round((ORIGIN[1] - float(p[1])) * SKEL_SCALE, 3),
    )


def bone_list() -> list[dict]:
    out = []
    for n, p, pos in R.BONES:
        rot, sx, sy, shx, shy = BONE_SETUP.get(n, (0.0, 1.0, 1.0, 0.0, 0.0))
        out.append(dict(
            name=n,
            parent=p,
            pos=(float(pos[0]), float(pos[1])),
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
            if p is None:
                self.local[b['name']] = sp
            else:
                # Account for parent setup scale/rot when computing local setup offset
                prot, psx, psy, pshx, pshy = self.setup_xform[p]
                dx = sp[0] - self.setup[p][0]
                dy = sp[1] - self.setup[p][1]
                if abs(prot) < 1e-6 and abs(psx - 1.0) < 1e-6 and abs(psy - 1.0) < 1e-6 and abs(pshx) < 1e-6 and abs(pshy) < 1e-6:
                    self.local[b['name']] = (dx, dy)
                else:
                    ax = math.radians(prot + pshx)
                    ay = math.radians(prot + 90.0 + pshy)
                    M2 = np.array([
                        [math.cos(ax) * psx, math.cos(ay) * psy],
                        [math.sin(ax) * psx, math.sin(ay) * psy],
                    ])
                    loc = np.linalg.solve(M2, np.array([dx, dy]))
                    self.local[b['name']] = (float(loc[0]), float(loc[1]))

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


def _pack_shelf(sizes: dict[str, tuple[int, int]], pw: int, ph: int, pad: int):
    rects = {}
    x = y = shelf = 0
    for n in sorted(sizes, key=lambda k: (-sizes[k][1], -sizes[k][0])):
        w, h = sizes[n][0] + 2 * pad, sizes[n][1] + 2 * pad
        if w > pw:
            return None
        if x + w > pw:
            x = 0
            y += shelf
            shelf = 0
        if y + h > ph:
            return None
        rects[n] = (x + pad, y + pad)
        x += w
        shelf = max(shelf, h)
    return rects


def _bleed_straight_alpha(im: Image.Image, iters: int = 5) -> Image.Image:
    """Bleed RGB colors into adjacent transparent pixels so linear sampling never halo-bleeds."""
    P = np.array(im, dtype=np.float32)
    known = P[..., 3] > 2
    col = P[..., :3].copy()
    k3 = np.ones((3, 3), np.uint8)
    for _ in range(iters):
        dil = cv2.dilate(known.astype(np.uint8), k3) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = dil & (~known)
        if not new.any():
            break
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = dil
    P[..., :3] = col
    return Image.fromarray(np.clip(P, 0, 255).astype(np.uint8), 'RGBA')


def build() -> None:
    os.makedirs(HERE / 'out', exist_ok=True)
    meta = json.loads((HERE / 'parts/meta.json').read_text('utf-8'))
    bones = bone_list()
    sk_setup = Skel(bones)
    W_rest = sk_setup.world({})
    W_rest_inv = {n: np.linalg.inv(M) for n, M in W_rest.items()}
    bidx = {b['name']: i for i, b in enumerate(bones)}

    att_names = all_attachment_names()
    raw_imgs = {n: Image.open(HERE / f'parts/{n}.png').convert('RGBA') for n in att_names}
    per_part_scale = getattr(R, 'PART_TEX_SCALE', {})

    PAD = 5  # >= 4px pad + RGB bleed prevents any linear-filter atlas seam

    # Pick highest uniform supersampling TEX_SCALE fitting cleanly inside POT <= MAX_ATLAS_DIM
    tex_candidates = getattr(R, 'TEX_SCALE_CANDIDATES', [0.78, 0.72, 0.66, 0.62, 0.58, 0.54, 0.50, 0.46, 0.42, 0.38])
    dim_candidates = [(512, 512), (1024, 512), (512, 1024), (1024, 1024)]
    dim_candidates = [(w, h) for (w, h) in dim_candidates if w <= MAX_ATLAS_DIM and h <= MAX_ATLAS_DIM]

    chosen = None
    for ts in tex_candidates:
        sizes = {}
        for n, im in raw_imgs.items():
            ps = ts * float(per_part_scale.get(n, 1.0))
            sizes[n] = (max(4, int(round(im.width * ps))), max(4, int(round(im.height * ps))))
        for cw, ch in dim_candidates:
            rects = _pack_shelf(sizes, cw, ch, PAD)
            if rects is not None:
                chosen = (ts, cw, ch, sizes, rects)
                break
        if chosen is not None:
            break
    assert chosen is not None, f'Failed to pack atlas <= {MAX_ATLAS_DIM}x{MAX_ATLAS_DIM}!'
    tex_scale, PW, PH, sizes, rects = chosen

    # Premultiplied resize so transparent edges never pick up black/white fringes
    imgs = {}
    for n, im in raw_imgs.items():
        tw, th = sizes[n]
        if (tw, th) == im.size:
            imgs[n] = im
        else:
            arr = np.array(im, dtype=np.float32)
            a = arr[..., 3:4] / 255.0
            pm = np.concatenate([arr[..., :3] * a, arr[..., 3:4]], axis=2)
            pm_r = cv2.resize(pm, (tw, th), interpolation=cv2.INTER_AREA)
            ar = pm_r[..., 3:4]
            rgb = np.where(ar > 0.5, pm_r[..., :3] / np.maximum(ar / 255.0, 1e-4), 0.0)
            out_a = np.dstack([np.clip(rgb, 0, 255), np.clip(ar, 0, 255)]).astype(np.uint8)
            imgs[n] = Image.fromarray(out_a, 'RGBA')

    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for n, (x, y) in rects.items():
        page.paste(imgs[n], (x, y))
    page = _bleed_straight_alpha(page, iters=5)
    page.save(HERE / f'out/{NAME}.png', optimize=True)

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

    def grid_mesh(n: str, spacing: int):
        al = np.array(raw_imgs[n])[..., 3]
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
        return verts + np.array([meta[n]['x'], meta[n]['y']], dtype=float), uvs, tris

    unscaled_local_atts = set(getattr(R, 'UNSCALED_LOCAL_ATTS', ()))

    def spine_vertices(att_name: str, world: np.ndarray, wts: list):
        """Encode weighted mesh vertices in each bone's setup-pose local frame.
        For UNSCALED_LOCAL_ATTS (e.g. circular spinning pulley wheel under perspective squash bone),
        keep circular un-squashed local coordinates so the parent squash turns 360deg spin into a true 3/4 oval!
        """
        keep_circle = att_name in unscaled_local_atts
        out = []
        for p, wl in zip(world, wts):
            sp = S(p)
            out.append(len(wl))
            for b, w in wl:
                if keep_circle:
                    bp = sk_setup.setup[b]
                    lx, ly = sp[0] - bp[0], sp[1] - bp[1]
                else:
                    Mi = W_rest_inv[b]
                    lx = Mi[0, 0] * sp[0] + Mi[0, 1] * sp[1] + Mi[0, 2]
                    ly = Mi[1, 0] * sp[0] + Mi[1, 1] * sp[1] + Mi[1, 2]
                out += [bidx[b], round(float(lx), 3), round(float(ly), 3), round(float(w), 4)]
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
            world, uvs, tris = grid_mesh(att, SPC.get(att, 36))
            wts = R.weights(sname if sname in GLOW_OF else base, world)
            mesh[att] = dict(world=world.tolist(), uvs=uvs.tolist(), tris=tris, wts=wts)
            sv = spine_vertices(att, world, wts)
            attachments[sname][att] = {
                'type': 'mesh',
                'uvs': [round(float(v), 5) for v in uvs.flatten()],
                'triangles': tris,
                'vertices': sv,
                'hull': 0,
                'width': round(meta[att]['w'] * SKEL_SCALE, 2),
                'height': round(meta[att]['h'] * SKEL_SCALE, 2),
            }
        sl = {'name': sname, 'bone': R.SKIN[base][0][0], 'attachment': slot_atts[0]}
        if sname in GLOW_OF or sname in additive_slots:
            sl['blend'] = 'additive'
        if sname in GLOW_OF or sname in hidden_at_rest:
            sl['color'] = 'ffffff00'
        slots.append(sl)

    (HERE / 'out/rig_static.json').write_text(
        json.dumps(dict(
            bones=bones,
            slots=slots,
            attachments=attachments,
            page=[PW, PH],
            tex_scale=tex_scale,
            skel_scale=SKEL_SCALE,
            pad=PAD,
            mesh=mesh,
        )),
        encoding='utf-8',
    )
    supersamp = tex_scale / SKEL_SCALE
    print(
        f'Built {NAME} atlas {PW}x{PH} (tex_scale={tex_scale:.2f}, {supersamp:.2f}x supersampled vs 1:1 Godot px, pad={PAD}px): '
        f'bones={len(bones)}, slots={len(slots)}, atts={len(mesh)}, '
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


def hexcol(r: float, g: float, b: float, a: float) -> str:
    return ''.join(f'{int(round(clamp(v) * 255)):02x}' for v in (r, g, b, a))


def simulate(sk: Skel, A, name: str, dur: float, loop: bool) -> list[dict]:
    n = int(math.ceil(dur * FPS - 1e-9))
    dt = 1.0 / FPS
    out = []
    post = getattr(R, 'post', None)
    spin_bones = set(getattr(R, 'SPIN_BONES', ()))
    for k in range(n + 1):
        if loop and k == n:
            tt = dur
        elif loop:
            tt = (k * dt) % dur
        else:
            tt = min(k * dt, dur)
        f = A.FUNCS[name](tt)
        P = Pose(f.P)
        if post:
            post(P, sk.world(P), f, sk)
        t_out = round(dur, 5) if (loop and k == n) else round(min(k * dt, dur), 5)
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
    if loop:
        # Preserve exact full-turn multiples (+/-360*k) on spinning pulley wheels while zeroing loop drift!
        end_pose = dict(out[0]['pose'])
        for sb in spin_bones:
            if sb in out[-1]['pose'] and sb in out[0]['pose']:
                r0 = out[0]['pose'][sb][0]
                re = out[-1]['pose'][sb][0]
                turns = round((re - r0) / 360.0)
                v0 = out[0]['pose'][sb]
                end_pose[sb] = (r0 + turns * 360.0,) + v0[1:]
        out[-1] = {
            't': round(dur, 5),
            'pose': end_pose,
            'glow': dict(out[0]['glow']),
            'tint': out[0]['tint'],
            'slot_rgba': dict(out[0]['slot_rgba']),
            'slot_att': dict(out[0]['slot_att']),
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
            ks = reduce_keys(times, rot, (0.02,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-4 or abs(v[1]) > 1e-4 for v in tr):
            ks = reduce_keys(times, tr, (0.012, 0.012))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 3), 'y': round(tr[k][1], 3)} for k in ks]
        if any(abs(v[0] - 1.0) > 1e-4 or abs(v[1] - 1.0) > 1e-4 for v in sc):
            ks = reduce_keys(times, sc, (0.0005, 0.0005))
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
            ks = reduce_keys(times, vals, (0.005,) * 4)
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
            ks = reduce_keys(times, vals, (0.004,) * 4)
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

    exclude_bounds = hidden_at_rest | null_at_setup | set(GLOW_OF) | {'ground_shadow'}
    allw_pts = []
    for att_name, m in rig['mesh'].items():
        if att_name in exclude_bounds:
            continue
        for p in m['world']:
            allw_pts.append(S(p))
    allw = np.array(allw_pts, dtype=float)
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)

    all_event_names = sorted({ev for evs in A.EVENTS.values() for ev, _ in evs})
    for clip, evs in A.EVENTS.items():
        anim_json[clip]['events'] = [{'time': round(float(t), 4), 'name': ev} for ev, t in evs]

    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '_v3',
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
    th_x, th_y = sk.setup['trolley_hook']
    print(
        f'Exported Spine {SPINE_VERSION} JSON ({NAME}): '
        f'bounds=({x0:.2f},{y0:.2f})..({x1:.2f},{y1:.2f}) size={x1 - x0:.2f}x{y1 - y0:.2f}, '
        f'clips={len(allframes)}, events={all_event_names}, '
        f'trolley_hook Spine=({th_x:.2f},{th_y:.2f}) -> Godot=({th_x:.2f},{-th_y:.2f})'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
