"""Standalone Spine 4.2 (4.2.43) Rig Builder, Atlas Packer & Exporter for corsair_cutlass_bot.

Features:
- WORLD_SCALE: exports exact Godot scale=(1,1) skeleton/bone/mesh/translation units (~198 px tall)
- ATLAS_SCALE: supersampled crisp RGBA8888 atlas strictly <= 1024x1024 with 4px bleed padding
- Straight-alpha bleed BEFORE Lanczos downsampling to guarantee zero dark/white edge halos
- Exact inverse-setup bone binding so BONE_SETUP foreshortening planes reconstruct rest pose bit-accurately
- 7-tuple (r, dx, dy, sx, sy, shx, shy) Spine 4.2 timelines with additive blend & hidden VFX slots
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
ATLAS_SCALE = float(getattr(R, 'ATLAS_SCALE', 1.0))
SPINE_VERSION = getattr(R, 'SPINE_VERSION', '4.2.43')
GLOW_OF = getattr(R, 'GLOW_OF', {})
SLOT_ATTACHMENTS = getattr(R, 'SLOT_ATTACHMENTS', {})
BONE_SETUP = getattr(R, 'BONE_SETUP', {})  # bone -> (rot_deg, sx, sy, shx_deg, shy_deg)
FPS = 60


def S(p: tuple[float, float]) -> tuple[float, float]:
    """Convert native source image (px, py) [Y-down] to Spine world coordinates [Y-up] at Godot scale=(1,1)."""
    return ((p[0] - ORIGIN[0]) * WORLD_SCALE, (ORIGIN[1] - p[1]) * WORLD_SCALE)


def bleed_rgb(arr_rgba: np.ndarray, iters: int = 4) -> np.ndarray:
    """Bleed opaque foreground RGB into adjacent transparent pixels (preserves alpha)."""
    out = arr_rgba.astype(np.float32).copy()
    known = out[..., 3] > 2.0
    col = out[..., :3].copy()
    ker = np.ones((3, 3), np.uint8)
    for _ in range(iters):
        k = cv2.dilate(known.astype(np.uint8), ker) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & (~known)
        if not np.any(new):
            break
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    out[..., :3] = col
    return np.clip(out, 0, 255).astype(np.uint8)


def resize_clean_rgba(im: Image.Image, scale: float) -> Image.Image:
    """Downsample straight-alpha RGBA cleanly without dark edge fringes."""
    if abs(scale - 1.0) < 1e-4:
        return im
    nw = max(2, int(round(im.width * scale)))
    nh = max(2, int(round(im.height * scale)))
    arr = bleed_rgb(np.array(im.convert('RGBA')), iters=4)
    rgb = Image.fromarray(arr[..., :3], 'RGB').resize((nw, nh), Image.Resampling.LANCZOS)
    alp = Image.fromarray(arr[..., 3], 'L').resize((nw, nh), Image.Resampling.LANCZOS)
    out = np.dstack([np.array(rgb), np.array(alp)])
    return Image.fromarray(out, 'RGBA')


def bone_list() -> list[dict]:
    out = []
    for n, p, pos in R.BONES:
        rot, sx, sy, shx, shy = BONE_SETUP.get(n, (0.0, 1.0, 1.0, 0.0, 0.0))
        out.append(dict(
            name=n,
            parent=p,
            pos=tuple(pos),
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
        self.local: dict[str, tuple[float, float]] = {}
        W_init: dict[str, np.ndarray] = {}
        for b in bones:
            n = b['name']
            p = b['parent']
            sp = self.setup[n]
            if p is None:
                lx, ly = sp
            else:
                Wp = W_init[p]
                dv = np.array([sp[0] - Wp[0, 2], sp[1] - Wp[1, 2]], dtype=float)
                lv = np.linalg.solve(Wp[:2, :2], dv)
                lx, ly = float(lv[0]), float(lv[1])
            self.local[n] = (lx, ly)
            brot, bsx, bsy, bshx, bshy = self.setup_xform[n]
            ax = math.radians(brot + bshx)
            ay = math.radians(brot + 90.0 + bshy)
            M = np.array([
                [math.cos(ax) * bsx, math.cos(ay) * bsy, lx],
                [math.sin(ax) * bsx, math.sin(ay) * bsy, ly],
                [0.0, 0.0, 1.0],
            ], dtype=float)
            W_init[n] = M if p is None else W_init[p] @ M
        self.rest_world = W_init
        self.rest_inv_lin = {n: np.linalg.inv(M[:2, :2]) for n, M in W_init.items()}

    def world(self, pose: dict) -> dict[str, np.ndarray]:
        W: dict[str, np.ndarray] = {}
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
            ], dtype=float)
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
    sk = Skel(bones)
    bidx = sk.idx

    att_names = all_attachment_names()
    raw_imgs = {n: Image.open(HERE / f'parts/{n}.png').convert('RGBA') for n in att_names}

    PAD = 4  # >= 4px pad + RGB alpha bleed to prevent linear-filter seam bleeding
    MAX_PAGE = int(getattr(R, 'MAX_ATLAS_SIZE', 1024))

    def try_pack(scale_f: float, PW: int, PH: int):
        scaled = {n: resize_clean_rgba(raw_imgs[n], scale_f) for n in att_names}
        rects = {}
        x = y = shelf = 0
        for n in sorted(scaled, key=lambda k: (-scaled[k].height, -scaled[k].width)):
            w, h = scaled[n].width + 2 * PAD, scaled[n].height + 2 * PAD
            if x + w > PW:
                x = 0
                y += shelf
                shelf = 0
            if y + h > PH:
                return None, None
            rects[n] = (x + PAD, y + PAD)
            x += w
            shelf = max(shelf, h)
        return rects, scaled

    candidates = [(512, 512), (1024, 512), (512, 1024), (1024, 1024)]
    candidates = [c for c in candidates if c[0] <= MAX_PAGE and c[1] <= MAX_PAGE]

    chosen_scale = ATLAS_SCALE
    PW = PH = MAX_PAGE
    rects = None
    imgs = None
    for s_try in [ATLAS_SCALE, ATLAS_SCALE * 0.92, ATLAS_SCALE * 0.85, ATLAS_SCALE * 0.78, ATLAS_SCALE * 0.70]:
        for cw, ch in candidates:
            r_try, i_try = try_pack(s_try, cw, ch)
            if r_try is not None:
                rects, imgs, PW, PH, chosen_scale = r_try, i_try, cw, ch, s_try
                break
        if rects is not None:
            break
    assert rects is not None and imgs is not None, f'Failed to pack atlas into <= {MAX_PAGE}x{MAX_PAGE}!'

    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for n, (x, y) in rects.items():
        page.paste(imgs[n], (x, y))
    P = bleed_rgb(np.array(page), iters=PAD)
    Image.fromarray(P, 'RGBA').save(HERE / f'out/{NAME}.png', optimize=True)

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
        return verts + np.array([meta[n]['x'], meta[n]['y']]), uvs, tris

    def spine_vertices(world: np.ndarray, wts: list):
        out = []
        for p, wl in zip(world, wts):
            sp = np.array(S((float(p[0]), float(p[1]))), dtype=float)
            out.append(len(wl))
            for b, w in wl:
                Mb = sk.rest_world[b]
                lv = sk.rest_inv_lin[b] @ (sp - Mb[:2, 2])
                out += [bidx[b], round(float(lv[0]), 3), round(float(lv[1]), 3), round(float(w), 5)]
        return out

    slot_list = slot_order_with_glows()
    attachments = {}
    slots = []
    mesh = {}
    atlas_rects = {n: [rects[n][0], rects[n][1], imgs[n].width, imgs[n].height] for n in rects}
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
            attachments[sname][att] = {
                'type': 'mesh',
                'uvs': [round(float(v), 5) for v in uvs.flatten()],
                'triangles': tris,
                'vertices': spine_vertices(world, wts),
                'hull': 0,
                'width': round(meta[att]['w'] * WORLD_SCALE, 2),
                'height': round(meta[att]['h'] * WORLD_SCALE, 2),
            }
        sl = {'name': sname, 'bone': R.SKIN[base][0][0], 'attachment': slot_atts[0]}
        if sname in GLOW_OF or sname in additive_slots:
            sl['blend'] = 'additive'
        if sname in GLOW_OF or sname in hidden_at_rest:
            sl['color'] = 'ffffff00'
        slots.append(sl)

    (HERE / 'out/rig_static.json').write_text(
        json.dumps(dict(
            bones=bones, slots=slots, attachments=attachments, page=[PW, PH],
            atlas_scale=chosen_scale, world_scale=WORLD_SCALE, atlas_rects=atlas_rects, mesh=mesh,
        )),
        encoding='utf-8',
    )
    print(
        f'Built {NAME} atlas {PW}x{PH} (atlas_scale={chosen_scale:.3f}, world_scale={WORLD_SCALE:.5f}): '
        f'bones={len(bones)}, slots={len(slots)}, attachments={len(mesh)}, '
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


def simulate(sk: Skel, A, name: str, dur: float, loop: bool):
    n = int(math.ceil(dur * FPS - 1e-9))
    dt = 1.0 / FPS
    out = []
    post = getattr(R, 'post', None)
    spin_bones = set(getattr(R, 'SPIN_BONES', ('trolley_wheel',)))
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
        p_end = dict(out[0]['pose'])
        for sb in spin_bones:
            if sb in out[-1]['pose']:
                v0 = out[0]['pose'].get(sb, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
                ve = out[-1]['pose'][sb]
                turns = round((ve[0] - v0[0]) / 360.0)
                if turns != 0:
                    p_end[sb] = (v0[0] + turns * 360.0, *v0[1:])
        out[-1] = dict(out[0], t=round(dur, 5), pose=p_end)
    return out


def build_anim(sk: Skel, rig: dict, frames: list[dict], glow_alpha: float, clip_name: str):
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
        if any(abs(v[0]) > 1e-4 for v in rot):
            ks = reduce_keys(times, rot, (0.005,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-4 or abs(v[1]) > 1e-4 for v in tr):
            ks = reduce_keys(times, tr, (0.004, 0.004))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 3), 'y': round(tr[k][1], 3)} for k in ks]
        if any(abs(v[0] - 1.0) > 1e-4 or abs(v[1] - 1.0) > 1e-4 for v in sc):
            ks = reduce_keys(times, sc, (0.0005, 0.0005))
            tl['scale'] = [{'time': round(times[k], 4), 'x': round(sc[k][0], 4), 'y': round(sc[k][1], 4)} for k in ks]
        if any(abs(v[0]) > 1e-4 or abs(v[1]) > 1e-4 for v in sh):
            ks = reduce_keys(times, sh, (0.015, 0.015))
            tl['shear'] = [{'time': round(times[k], 4), 'x': round(sh[k][0], 3), 'y': round(sh[k][1], 3)} for k in ks]
        if tl:
            for arr in tl.values():
                if arr[0]['time'] == 0:
                    del arr[0]['time']
            bones[b] = tl

    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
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

    for sl in slots.values():
        for arr in sl.values():
            if arr and arr[0].get('time') == 0:
                del arr[0]['time']
    return {'bones': bones, 'slots': slots}


def export() -> None:
    rig, sk = load_rig()
    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    additive_slots = set(getattr(R, 'ADDITIVE_SLOTS', ()))
    for sl in rig['slots']:
        if sl['name'] in additive_slots:
            sl['blend'] = 'additive'
        if sl['name'] in hidden_at_rest:
            sl['color'] = 'ffffff00'

    A = importlib.import_module('anims')
    ga = getattr(R, 'GLOW_ALPHA', 0.85)
    anim_json = {}
    allframes = {}
    for name, (dur, loop) in A.ANIMS.items():
        fr = simulate(sk, A, name, dur, loop)
        allframes[name] = fr
        anim_json[name] = build_anim(sk, rig, fr, ga, name)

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
            e['scaleX'] = round(bsx, 5)
        if abs(bsy - 1.0) > 1e-5:
            e['scaleY'] = round(bsy, 5)
        if abs(bshx) > 1e-4:
            e['shearX'] = round(bshx, 3)
        if abs(bshy) > 1e-4:
            e['shearY'] = round(bshy, 3)
        bones.append(e)

    exclude_bounds = hidden_at_rest | set(GLOW_OF) | {'ground_shadow'}
    allw_pts = []
    for att_name, m in rig['mesh'].items():
        if att_name in exclude_bounds:
            continue
        for p in m['world']:
            allw_pts.append(S((float(p[0]), float(p[1]))))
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
    th_x, th_y = sk.rest_world['trolley_hook'][0, 2], sk.rest_world['trolley_hook'][1, 2]
    print(
        f'Exported {NAME} Spine {SPINE_VERSION} JSON: bounds=({x0:.2f},{y0:.2f})..({x1:.2f},{y1:.2f}) '
        f'size={x1 - x0:.2f}x{y1 - y0:.2f} | clips={len(allframes)} | '
        f'trolley_hook Spine=({th_x:.2f}, {th_y:.2f}) Godot=({th_x:.2f}, {-th_y:.2f})'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
