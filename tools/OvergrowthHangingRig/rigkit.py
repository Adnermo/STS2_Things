"""Shared Spine 4.2.0 Rig Builder, Multi-Skin Atlas Packer, 240Hz Spring Physics Exporter
& STS2_Things Asset Packager for OvergrowthHangingRig.

Exact 1:1 parity with `SootSeagullRig/rigkit.py` & `package.py`:
- Spine `4.2.0` JSON schema with optional multi-skin support (`default` + named skins in same atlas)
- `2px` atlas padding + 6-iteration RGB edge dilation (`format: RGBA8888`, `filter: Linear,Linear`)
- Byte-identical `.atlas` and `.spatlas["atlas_data"]`
- Unique `<key>_skel_data.tres` per monster
"""
from __future__ import annotations

import json
import math
import pickle
import shutil
from dataclasses import dataclass, field
from pathlib import Path
from typing import Callable

import cv2
import numpy as np
from PIL import Image

from rigutil import Pose, clamp

FPS = 60
TAU = 2.0 * math.pi


def _ang(v) -> float:
    return math.atan2(v[1], v[0])


def _wrap(x: float) -> float:
    return (x + 180.0) % 360.0 - 180.0


def hexcol(r: float, g: float, b: float, a: float) -> str:
    return ''.join(f'{int(round(clamp(v) * 255)):02x}' for v in (r, g, b, a))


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


class Skel:
    def __init__(self, bones: list[dict], origin: tuple[float, float]):
        self.origin = origin
        self.bones = bones
        self.idx = {b['name']: i for i, b in enumerate(bones)}
        self.setup = {b['name']: self.S(b['pos']) for b in bones}
        self.setup_scale = {b['name']: (float(b.get('sx', 1.0)), float(b.get('sy', 1.0))) for b in bones}
        self.parent = {b['name']: b['parent'] for b in bones}
        self.local = {}
        for b in bones:
            p = b['parent']
            sp = self.setup[b['name']]
            self.local[b['name']] = sp if p is None else (sp[0] - self.setup[p][0], sp[1] - self.setup[p][1])

    def S(self, p) -> tuple[float, float]:
        return (round(float(p[0]) - self.origin[0], 2), round(self.origin[1] - float(p[1]), 2))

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


@dataclass
class RigSpec:
    name: str
    origin: tuple[float, float]
    bones: list[tuple[str, str | None, tuple[float, float]]]
    order: list[str]
    slot_bone: dict[str, str]
    weights_fn: Callable[[str, np.ndarray], list[list[tuple[str, float]]]]
    anims: dict[str, tuple[float, bool]]
    funcs: dict[str, Callable]
    events: dict[str, list[tuple[str, float]]] = field(default_factory=dict)
    spacing: dict[str, int] = field(default_factory=dict)
    glow_of: dict[str, str] = field(default_factory=dict)
    glow_alpha: float = 0.90
    additive_slots: tuple[str, ...] = ()
    hidden_at_rest: tuple[str, ...] = ()
    chains: dict[str, dict] = field(default_factory=dict)
    extra_skins: dict[str, dict[str, str]] = field(default_factory=dict)
    extra_attachments: dict[str, list[str]] = field(default_factory=dict)
    quad_filter: Callable[[str, float, float, float, float], bool] | None = None
    deform_fn: Callable[[str, np.ndarray, dict], np.ndarray] | None = None
    default_mix: float = 0.16


def _longest_increasing_subseq_indices(seq: list[int]) -> set[int]:
    n = len(seq)
    if n == 0:
        return set()
    dp = [1] * n
    prev = [-1] * n
    for i in range(n):
        for j in range(i):
            if seq[j] < seq[i] and dp[j] + 1 > dp[i]:
                dp[i] = dp[j] + 1
                prev[i] = j
    cur = max(range(n), key=lambda i: dp[i])
    chosen = set()
    while cur != -1:
        chosen.add(cur)
        cur = prev[cur]
    return chosen


def compute_spine_draw_order_offsets(setup_slots: list[str], target_order: list[str]) -> list[dict] | None:
    """Exact Spine 4.2 DrawOrderTimeline `offsets` array sorted by original slot index ascending."""
    if target_order == setup_slots:
        return None
    s_idx = {s: i for i, s in enumerate(setup_slots)}
    t_idx = {s: i for i, s in enumerate(target_order)}
    seq = [s_idx[s] for s in target_order]
    unchanged = {seq[i] for i in _longest_increasing_subseq_indices(seq)}
    offsets = []
    for orig_i, sname in enumerate(setup_slots):
        if orig_i not in unchanged:
            offsets.append({'slot': sname, 'offset': t_idx[sname] - orig_i})
    return offsets


def build_and_export(spec: RigSpec, parts_dir: Path, out_dir: Path, dest_dir: Path) -> dict:
    out_dir.mkdir(parents=True, exist_ok=True)
    dest_dir.mkdir(parents=True, exist_ok=True)

    meta = json.loads((parts_dir / 'meta.json').read_text('utf-8'))
    bones = [dict(name=n, parent=p, pos=tuple(pos), sx=1.0, sy=1.0) for n, p, pos in spec.bones]
    sk = Skel(bones, spec.origin)
    bidx = {b['name']: i for i, b in enumerate(bones)}
    bpos = {b['name']: b['pos'] for b in bones}

    # Collect all image keys needed in the atlas (default parts + glow parts + extra skin variant parts!)
    slot_list = []
    for n in spec.order:
        slot_list.append(n)
        for g, base in spec.glow_of.items():
            if base == n:
                slot_list.append(g)
    slot_list += [g for g in spec.glow_of if g not in slot_list]

    atlas_part_keys: list[str] = list(slot_list)
    for _skin_name, overrides in spec.extra_skins.items():
        for _slot_name, pk in overrides.items():
            if pk not in atlas_part_keys:
                atlas_part_keys.append(pk)
    for _slot_name, alt_list in spec.extra_attachments.items():
        for pk in alt_list:
            if pk not in atlas_part_keys:
                atlas_part_keys.append(pk)

    imgs = {pk: Image.open(parts_dir / f'{pk}.png').convert('RGBA') for pk in atlas_part_keys}

    # Shelf pack with 2px padding
    PAD = 2

    def pack(PW: int, PH: int):
        rects = {}
        x = y = shelf = 0
        for pk in sorted(imgs, key=lambda k: -imgs[k].height):
            w, h = imgs[pk].width + 2 * PAD, imgs[pk].height + 2 * PAD
            if x + w > PW:
                x = 0
                y += shelf
                shelf = 0
            if y + h > PH:
                return None
            rects[pk] = (x + PAD, y + PAD)
            x += w
            shelf = max(shelf, h)
        return rects

    PW = PH = 2048
    rects = None
    for cand_w, cand_h in [(1024, 1024), (2048, 1024), (1024, 2048), (2048, 1536), (2048, 2048), (4096, 2048)]:
        rects = pack(cand_w, cand_h)
        if rects:
            PW, PH = cand_w, cand_h
            break
    assert rects is not None, f'Failed to pack atlas for {spec.name}!'

    # 6-iteration RGB edge dilation to prevent dark bilinear bleeding
    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for pk, (rx, ry) in rects.items():
        page.paste(imgs[pk], (rx, ry))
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
    atlas_png_path = out_dir / f'{spec.name}.png'
    Image.fromarray(np.clip(P, 0, 255).astype(np.uint8)).save(atlas_png_path, optimize=True)

    atlas_lines = [
        f'{spec.name}.png',
        f'size: {PW},{PH}',
        'format: RGBA8888',
        'filter: Linear,Linear',
        'repeat: none',
    ]
    for pk, (rx, ry) in rects.items():
        w, h = imgs[pk].size
        atlas_lines += [
            pk,
            '  rotate: false',
            f'  xy: {rx}, {ry}',
            f'  size: {w}, {h}',
            f'  orig: {w}, {h}',
            '  offset: 0, 0',
            '  index: -1',
        ]
    atlas_text = '\n'.join(atlas_lines) + '\n'
    (out_dir / f'{spec.name}.atlas').write_text(atlas_text, encoding='utf-8', newline='\n')

    # Mesh builder with optional cleft-splitting quad filter!
    def grid_mesh(slot_name: str, pk: str, spacing: int):
        al = np.array(Image.open(parts_dir / f'{pk}.png'))[..., 3]
        h, w = al.shape
        ox_m, oy_m = meta[pk]['x'], meta[pk]['y']
        xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
        ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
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
                    if spec.quad_filter is not None:
                        if not spec.quad_filter(
                            slot_name,
                            ox_m + xs[i],
                            oy_m + ys[j],
                            ox_m + xs[i + 1],
                            oy_m + ys[j + 1],
                        ):
                            continue
                    a, b, c, d = V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1)
                    tris += [a, b, c, a, c, d]
        verts_arr = np.array(verts, float)
        uvs = np.stack([verts_arr[:, 0] / w, verts_arr[:, 1] / h], 1)
        return verts_arr + np.array([ox_m, oy_m]), uvs, tris

    def spine_vertices(world: np.ndarray, wts):
        out = []
        for p, wl in zip(world, wts):
            sp = sk.S(p)
            out.append(len(wl))
            for b, w in wl:
                bp = sk.S(bpos[b])
                out += [bidx[b], round(sp[0] - bp[0], 2), round(sp[1] - bp[1], 2), round(w, 4)]
        return out

    # Build default skin + slots + meshes
    default_atts = {}
    slots = []
    mesh_map = {}
    hidden_set = set(spec.hidden_at_rest)
    for n in slot_list:
        base = spec.glow_of.get(n, n)
        world, uvs, tris = grid_mesh(n, n, spec.spacing.get(n, 24))
        wts = spec.weights_fn(base, world)
        mesh_map[n] = dict(world=world.tolist(), uvs=uvs.tolist(), tris=tris, wts=wts, part=n)
        default_atts[n] = {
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
        for alt_pk in spec.extra_attachments.get(n, []):
            aworld, auvs, atris = grid_mesh(n, alt_pk, spec.spacing.get(n, 24))
            awts = spec.weights_fn(base, aworld)
            mesh_map[f'{n}::{alt_pk}'] = dict(world=aworld.tolist(), uvs=auvs.tolist(), tris=atris, wts=awts, part=alt_pk)
            default_atts[n][alt_pk] = {
                'type': 'mesh',
                'path': alt_pk,
                'uvs': [round(float(v), 5) for v in auvs.flatten()],
                'triangles': atris,
                'vertices': spine_vertices(aworld, awts),
                'hull': 0,
                'width': meta[alt_pk]['w'],
                'height': meta[alt_pk]['h'],
            }
        sl = {'name': n, 'bone': spec.slot_bone[base]}
        if n not in hidden_set:
            sl['attachment'] = n
        if n in spec.glow_of or n in spec.additive_slots:
            sl['blend'] = 'additive'
        if n in spec.glow_of:
            sl['color'] = 'ffffff00'
        slots.append(sl)

    skins_payload = [{'name': 'default', 'attachments': default_atts}]
    extra_meshes = {}
    for skin_name, overrides in spec.extra_skins.items():
        sk_atts = {}
        sk_ms = {}
        for n in slot_list:
            base = spec.glow_of.get(n, n)
            pk = overrides.get(n, n)
            if pk == n:
                # Non-overridden slots fall back to `default` skin in Spine so they share
                # attachment identity and inherit `default` deform timelines cleanly.
                sk_ms[n] = mesh_map[n]
            else:
                world, uvs, tris = grid_mesh(n, pk, spec.spacing.get(n, 24))
                wts = spec.weights_fn(base, world)
                sk_ms[n] = dict(world=world.tolist(), uvs=uvs.tolist(), tris=tris, wts=wts, part=pk)
                sk_atts[n] = {
                    n: {
                        'type': 'mesh',
                        'path': pk,
                        'uvs': [round(float(v), 5) for v in uvs.flatten()],
                        'triangles': tris,
                        'vertices': spine_vertices(world, wts),
                        'hull': 0,
                        'width': meta[pk]['w'],
                        'height': meta[pk]['h'],
                    }
                }
        skins_payload.append({'name': skin_name, 'attachments': sk_atts})
        extra_meshes[skin_name] = sk_ms

    # Simulate all animations at 60Hz (with 240Hz spring chains if configured!)
    def simulate(clip_name: str, dur: float, loop: bool):
        n_steps = int(math.ceil(dur * FPS - 1e-9))
        sub = 4
        dt = 1.0 / (FPS * sub)
        warm = 2 if loop else 0
        total = (warm + 1) * n_steps * sub if loop else n_steps * sub
        cb = [b for c in spec.chains.values() for b in c['bones']]
        state = {b: [0.0, 0.0] for b in cb}
        prev = {}
        out = []

        for k in range(total + 1):
            if loop and k == total:
                tt = dur
            elif loop:
                tt = (k * dt) % dur
            else:
                tt = min(k * dt, dur)
            f = spec.funcs[clip_name](tt)
            P_pose = Pose(f.P)

            if spec.chains:
                W = sk.world(P_pose)
                smix = float(f.extra.get('spring_mix', 1.0))
                for cname, c in spec.chains.items():
                    bones_c = c['bones']
                    b0 = bones_c[0]
                    host = sk.parent[b0]
                    M = W[host]
                    base_pt = (M @ np.array([*sk.local[b0], 1.0]))[:2]
                    hang = math.degrees(_ang(M[:2, 0]))
                    if cname in prev:
                        pb, pv, ph, pw = prev[cname]
                        vel = (base_pt - pb) / dt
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
                    prev[cname] = (base_pt, vel, hang, om_h)

                    gmix = float(c.get('gravity_mix', 0.0))
                    clamp_deg = float(c.get('clamp', 32.0))
                    gain = float(c.get('gain', 0.012))
                    rgain = float(c.get('rgain', 0.008))
                    taper = float(c.get('taper', 0.08))
                    drive = -acc[0]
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
                        P_pose.add(b, r=applied)

            if k >= warm * n_steps * sub and (k - warm * n_steps * sub) % sub == 0:
                step_idx = (k - warm * n_steps * sub) // sub
                t_out = round(dur, 5) if (loop and step_idx == n_steps) else round(min(step_idx / FPS, dur), 5)
                slot_rgba = {s: tuple(col) for s, col in f.extra.get('slot_rgba', {}).items()}
                slot_att = dict(f.extra.get('slot_att', {}))
                draw_order = list(f.extra['draw_order']) if 'draw_order' in f.extra and f.extra['draw_order'] is not None else None
                deform_params = dict(f.extra.get('deform', {}))
                deform_map = {}
                if spec.deform_fn is not None and deform_params:
                    for sname in deform_params:
                        if sname in mesh_map:
                            wpts = np.asarray(mesh_map[sname]['world'], dtype=np.float64)
                            dxy = np.asarray(spec.deform_fn(sname, wpts, deform_params), dtype=np.float64)
                            if dxy.shape == wpts.shape and np.max(np.abs(dxy)) > 0.02:
                                deform_map[sname] = dxy.astype(np.float32)
                out.append({
                    't': t_out,
                    'pose': dict(P_pose),
                    'glow': {g: clamp(f.glow.get(g, 0.0)) for g in spec.glow_of},
                    'tint': tuple(f.tint),
                    'slot_rgba': slot_rgba,
                    'slot_att': slot_att,
                    'draw_order': draw_order,
                    'deform': deform_map,
                })

        if loop:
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

    def build_anim(frames: list[dict]):
        times = [f['t'] for f in frames]
        bones_tl = {}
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
                bones_tl[b] = tl

        slots_tl = {}
        for g in spec.glow_of:
            vals = []
            for f in frames:
                gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
                ov = f['slot_rgba'].get(g, (1.0, 1.0, 1.0, 1.0))
                a = clamp(spec.glow_alpha * f['glow'].get(g, 0.0) * gt[3] * ov[3])
                vals.append((clamp(ov[0]), clamp(ov[1]), clamp(ov[2]), a))
            ks = reduce_keys(times, vals, (0.006,) * 4)
            slots_tl[g] = {'rgba': [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]}

        for s in slots:
            sname = s['name']
            if sname in spec.glow_of:
                continue
            setup_att = None if sname in hidden_set else sname
            vals = []
            for f in frames:
                gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
                ov = f['slot_rgba'].get(sname, (1.0, 1.0, 1.0, 1.0))
                vals.append((
                    clamp(gt[0] * ov[0]),
                    clamp(gt[1] * ov[1]),
                    clamp(gt[2] * ov[2]),
                    clamp(gt[3] * ov[3]),
                ))
            if any(any(abs(c - 1.0) > 1e-3 for c in v) for v in vals):
                ks = reduce_keys(times, vals, (0.004,) * 4)
                slots_tl.setdefault(sname, {})['rgba'] = [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]

            att_seq = [f.get('slot_att', {}).get(sname, setup_att) for f in frames]
            if any(a != setup_att for a in att_seq):
                att_keys = []
                prev_a = object()
                for idx_k, aval in enumerate(att_seq):
                    if idx_k == 0 or aval != prev_a:
                        att_keys.append({'time': round(times[idx_k], 4), 'name': aval})
                        prev_a = aval
                slots_tl.setdefault(sname, {})['attachment'] = att_keys

        for sl in slots_tl.values():
            for arr in sl.values():
                if arr and arr[0].get('time') == 0:
                    del arr[0]['time']

        anim_out: dict = {'bones': bones_tl, 'slots': slots_tl}

        # Native Spine 4.2 Mesh Deform Timelines (handles both single-bone & multi-bone weighted meshes!)
        deform_slots = sorted({sn for f in frames for sn in f.get('deform', {}).keys()})
        if deform_slots:
            def _encode_deform_verts(sname: str, dxy: np.ndarray) -> list[float]:
                wts = mesh_map[sname]['wts']
                out_v: list[float] = []
                for vi, wl in enumerate(wts):
                    dx = round(float(dxy[vi, 0]), 2)
                    dy = round(float(dxy[vi, 1]), 2)
                    for _b, _w in wl:
                        out_v.append(dx)
                        out_v.append(dy)
                return out_v

            n_f = len(frames)
            idxs = sorted(set(list(range(0, n_f, 2)) + [n_f - 1]))
            att_default_tl: dict = {}
            for sname in deform_slots:
                keys_out = []
                for ki in idxs:
                    f = frames[ki]
                    dxy = f.get('deform', {}).get(sname)
                    entry: dict = {'time': round(times[ki], 4)}
                    if dxy is not None and np.max(np.abs(dxy)) > 0.04:
                        entry['vertices'] = _encode_deform_verts(sname, dxy)
                    keys_out.append(entry)
                if keys_out and keys_out[0]['time'] == 0:
                    del keys_out[0]['time']
                att_default_tl[sname] = {sname: {'deform': keys_out}}
            skins_att_tl: dict = {'default': att_default_tl}
            for skin_name, overrides in spec.extra_skins.items():
                sk_tl = {sname: dict(val) for sname, val in att_default_tl.items() if overrides.get(sname, sname) != sname}
                if sk_tl:
                    skins_att_tl[skin_name] = sk_tl
            anim_out['attachments'] = skins_att_tl

        # Native Spine 4.2 DrawOrder Timeline
        setup_order = [s['name'] for s in slots]
        do_keys = []
        prev_order = None
        for f in frames:
            ord_cur = f.get('draw_order') or setup_order
            if ord_cur != prev_order:
                offsets = compute_spine_draw_order_offsets(setup_order, ord_cur)
                entry = {'time': round(f['t'], 4)}
                if offsets is not None:
                    entry['offsets'] = offsets
                do_keys.append(entry)
                prev_order = list(ord_cur)
        if len(do_keys) > 1 or (len(do_keys) == 1 and 'offsets' in do_keys[0]):
            if do_keys[0]['time'] == 0:
                del do_keys[0]['time']
            anim_out['drawOrder'] = do_keys

        return anim_out

    anim_json = {}
    allframes = {}
    for clip_name, (dur, loop) in spec.anims.items():
        fr = simulate(clip_name, dur, loop)
        allframes[clip_name] = fr
        anim_json[clip_name] = build_anim(fr)

    all_event_names = sorted({ev for evs in spec.events.values() for ev, _ in evs})
    for clip_name, evs in spec.events.items():
        if clip_name in anim_json:
            anim_json[clip_name]['events'] = [{'time': t, 'name': ev} for ev, t in evs]

    bones_json = []
    for b in bones:
        e = {'name': b['name']}
        if b['parent']:
            e['parent'] = b['parent']
        lx, ly = sk.local[b['name']]
        if abs(lx) > 1e-6:
            e['x'] = round(lx, 2)
        if abs(ly) > 1e-6:
            e['y'] = round(ly, 2)
        bones_json.append(e)

    # Compute setup bounds
    W_rest = sk.world({})
    allw = []
    for sname, m in mesh_map.items():
        if '::' in sname or sname in spec.glow_of or sname in hidden_set:
            continue
        for p, wl in zip(m['world'], m['wts']):
            sp = sk.S(p)
            wx = wy = 0.0
            for b, w in wl:
                bp = sk.setup[b]
                M = W_rest[b]
                lx, ly = sp[0] - bp[0], sp[1] - bp[1]
                wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
                wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
            allw.append((wx, wy))
    allw_arr = np.array(allw)
    x0, y0 = allw_arr.min(0)
    x1, y1 = allw_arr.max(0)

    skel_json = {
        'skeleton': {
            'hash': spec.name.replace('_', '') + '42',
            'spine': '4.2.0',
            'x': round(float(x0), 2),
            'y': round(float(y0), 2),
            'width': round(float(x1 - x0), 2),
            'height': round(float(y1 - y0), 2),
            'images': './',
            'audio': '',
        },
        'bones': bones_json,
        'slots': slots,
        'skins': skins_payload,
        'events': {ev: {} for ev in all_event_names},
        'animations': anim_json,
    }

    spjson_text = json.dumps(skel_json, separators=(',', ':'))
    (out_dir / f'{spec.name}.json').write_text(spjson_text, encoding='utf-8', newline='\n')

    rig_static = dict(
        name=spec.name,
        origin=list(spec.origin),
        bones=bones,
        slots=slots,
        skins=skins_payload,
        page=[PW, PH],
        mesh=mesh_map,
        extra_meshes=extra_meshes,
        glow_of=spec.glow_of,
        additive_slots=list(spec.additive_slots),
    )
    (out_dir / 'rig_static.json').write_text(json.dumps(rig_static), encoding='utf-8')
    with open(out_dir / 'frames.pkl', 'wb') as fh:
        pickle.dump(allframes, fh)

    # Package directly into STS2_Things/animations/monsters/<name>/
    res = f'res://STS2_Things/animations/monsters/{spec.name}'
    (dest_dir / f'{spec.name}.spjson').write_text(spjson_text, encoding='utf-8', newline='\n')
    (dest_dir / f'{spec.name}.atlas').write_text(atlas_text, encoding='utf-8', newline='\n')
    shutil.copy2(atlas_png_path, dest_dir / f'{spec.name}.png')
    (dest_dir / f'{spec.name}.spatlas').write_text(
        json.dumps(
            {
                'source_path': f'{res}/{spec.name}.atlas',
                'atlas_data': atlas_text,
                'normal_texture_prefix': 'n',
                'specular_texture_prefix': 's',
            },
            separators=(',', ':'),
        ),
        encoding='utf-8',
        newline='\n',
    )
    (dest_dir / f'{spec.name}_skel_data.tres').write_text(
        f'''[gd_resource type="SpineSkeletonDataResource" load_steps=3 format=3]

[ext_resource type="SpineAtlasResource" path="{res}/{spec.name}.spatlas" id="1_atlas"]
[ext_resource type="SpineSkeletonFileResource" path="{res}/{spec.name}.spjson" id="2_skeleton"]

[resource]
atlas_res = ExtResource("1_atlas")
skeleton_file_res = ExtResource("2_skeleton")
default_mix = {spec.default_mix}
''',
        encoding='utf-8',
        newline='\n',
    )

    summary = {
        'name': spec.name,
        'atlas_size': f'{PW}x{PH}',
        'bones': len(bones_json),
        'slots': len(slots),
        'skins': [s['name'] for s in skins_payload],
        'animations': list(anim_json.keys()),
        'events': {k: v['events'] for k, v in anim_json.items() if 'events' in v},
        'bounds': (round(float(x0), 1), round(float(y0), 1), round(float(x1), 1), round(float(y1), 1)),
        'verts': sum(len(m['world']) for m in mesh_map.values()),
        'tris': sum(len(m['tris']) // 3 for m in mesh_map.values()),
    }
    print(
        f'[rig] {spec.name}: atlas={PW}x{PH}, bones={summary["bones"]}, slots={summary["slots"]}, '
        f'skins={summary["skins"]}, anims={len(summary["animations"])}, '
        f'verts={summary["verts"]}, tris={summary["tris"]}, bounds={summary["bounds"]}'
    )
    return summary
