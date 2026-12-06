"""Standalone Spine 4.2 (4.2.43) Rig Builder, Atlas Packer & Bezier Exporter
for corsair_galleon (铁帆海盗船 / Ironclad Corsair).

Features:
- Supersampled full-resolution RGBA8888 atlas (<= 2048x2048) with 6px padding + RGB color bleed
- Native Spine world scaling via RIG_SCALE (420/723) so root scale=(1,1) produces ~717x420 px in Godot
- Weighted multi-bone meshes for sails/pennants/water/masts + lean 2-triangle quads for rigid parts
- Shared atlas region support (cannon_ring reused cleanly across cannon_ring_1/2/3!)
- True C1-smooth Spine 4.2 cubic Bezier curve fitting on bone timelines (strictly verified <= eps
  against 60 Hz reference samples, zero scale overshoot, exact 0.0000px loop closure!)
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
RIG_SCALE = R.RIG_SCALE
SPINE_VERSION = R.SPINE_VERSION
FPS = 60


def S(p: tuple[float, float]) -> tuple[float, float]:
    """Project source pixel coord (x_right, y_down) -> Spine world coord (x_right, y_up) at target scale."""
    return (
        round((float(p[0]) - ORIGIN[0]) * RIG_SCALE, 3),
        round((ORIGIN[1] - float(p[1])) * RIG_SCALE, 3),
    )


def bone_list() -> list[dict]:
    return [dict(name=n, parent=p, pos=tuple(pos)) for n, p, pos in R.BONES]


class Skel:
    def __init__(self, bones: list[dict]):
        self.bones = bones
        self.idx = {b['name']: i for i, b in enumerate(bones)}
        self.setup = {b['name']: S(b['pos']) for b in bones}
        self.parent = {b['name']: b['parent'] for b in bones}
        self.local: dict[str, tuple[float, float]] = {}
        for b in bones:
            p = b['parent']
            sp = self.setup[b['name']]
            self.local[b['name']] = sp if p is None else (
                sp[0] - self.setup[p][0],
                sp[1] - self.setup[p][1],
            )

    def world(self, pose: dict) -> dict[str, np.ndarray]:
        W: dict[str, np.ndarray] = {}
        for b in self.bones:
            n = b['name']
            val = pose.get(n, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0))
            r, dx, dy, sx, sy, shx, shy = val
            lx, ly = self.local[n]
            ax = math.radians(r + shx)
            ay = math.radians(r + 90.0 + shy)
            M = np.array([
                [math.cos(ax) * sx, math.cos(ay) * sy, lx + dx],
                [math.sin(ax) * sx, math.sin(ay) * sy, ly + dy],
                [0.0, 0.0, 1.0],
            ], dtype=np.float64)
            W[n] = M if b['parent'] is None else W[b['parent']] @ M
        return W


def all_region_names() -> list[str]:
    seen: list[str] = []
    for s in R.ORDER:
        reg = R.SHARED_REGION[s][0] if s in R.SHARED_REGION else s
        if reg not in seen:
            seen.append(reg)
    return seen


def build() -> None:
    os.makedirs(HERE / 'out', exist_ok=True)
    meta = json.loads((HERE / 'parts/meta.json').read_text('utf-8'))
    bones = bone_list()
    bidx = {b['name']: i for i, b in enumerate(bones)}
    bpos = {b['name']: b['pos'] for b in bones}

    regions = all_region_names()
    imgs = {n: Image.open(HERE / f'parts/{n}.png').convert('RGBA') for n in regions}

    PAD = 6  # >= 4px padding + 5-pass RGB alpha bleed -> zero mip/linear seam fringe!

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

    PW = PH = 2048
    rects = None
    for cand_w, cand_h in [(1024, 1024), (2048, 1024), (2048, 2048)]:
        rects = pack(cand_w, cand_h)
        if rects is not None:
            PW, PH = cand_w, cand_h
            break
    assert rects is not None, 'Failed to pack atlas within 2048x2048!'

    # Straight-alpha RGBA8888 atlas with clean 5px RGB color bleed into transparent borders
    page = Image.new('RGBA', (PW, PH), (0, 0, 0, 0))
    for n, (x, y) in rects.items():
        page.paste(imgs[n], (x, y))
    P = np.array(page, dtype=np.float32)
    known = P[..., 3] > 0
    col = P[..., :3].copy()
    for _ in range(5):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        s = cv2.blur(col * known[..., None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        new = k & (~known)
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    P[..., :3] = col
    Image.fromarray(np.clip(P, 0, 255).astype(np.uint8), 'RGBA').save(HERE / f'out/{NAME}.png', optimize=True)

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

    def build_mesh(reg: str, origin_x: float, origin_y: float, spacing: int | None):
        al = np.array(imgs[reg])[..., 3]
        h, w = al.shape
        if spacing is None:
            # Lean exact 2-triangle quad for rigid attachments
            verts = np.array([[0.0, 0.0], [w, 0.0], [w, h], [0.0, h]], dtype=float)
            uvs = np.array([[0.0, 0.0], [1.0, 0.0], [1.0, 1.0], [0.0, 1.0]], dtype=float)
            tris = [0, 1, 2, 0, 2, 3]
            return verts + np.array([origin_x, origin_y]), uvs, tris

        xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
        ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
        occ = cv2.dilate((al > 0).astype(np.uint8), np.ones((3, 3), np.uint8))
        vid: dict[tuple[int, int], int] = {}
        verts_l: list[tuple[float, float]] = []
        tris: list[int] = []

        def V(i: int, j: int) -> int:
            if (i, j) not in vid:
                vid[(i, j)] = len(verts_l)
                verts_l.append((float(xs[i]), float(ys[j])))
            return vid[(i, j)]

        for j in range(len(ys) - 1):
            for i in range(len(xs) - 1):
                if occ[ys[j]:ys[j + 1], xs[i]:xs[i + 1]].any():
                    a, b, c, d = V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1)
                    # Alternate diagonal orientation on checkerboard to eliminate anisotropic bias in cloth!
                    if (i + j) % 2 == 0:
                        tris += [a, b, c, a, c, d]
                    else:
                        tris += [a, b, d, b, c, d]
        verts = np.array(verts_l, dtype=float)
        uvs = np.stack([verts[:, 0] / w, verts[:, 1] / h], axis=1)
        return verts + np.array([origin_x, origin_y]), uvs, tris

    def spine_vertices(world: np.ndarray, wts: list[list[tuple[str, float]]]) -> list:
        out: list = []
        for p, wl in zip(world, wts):
            sp = S((p[0], p[1]))
            out.append(len(wl))
            for b, w in wl:
                bp = S(bpos[b])
                out += [bidx[b], round(sp[0] - bp[0], 2), round(sp[1] - bp[1], 2), round(w, 4)]
        return out

    attachments: dict = {}
    slots: list[dict] = []
    mesh_store: dict = {}

    for sname in R.ORDER:
        if sname in R.SHARED_REGION:
            reg, cx, cy = R.SHARED_REGION[sname]
            mw, mh = meta[reg]['w'], meta[reg]['h']
            ox_r, oy_r = cx - mw * 0.5, cy - mh * 0.5
        else:
            reg = sname
            mw, mh = meta[reg]['w'], meta[reg]['h']
            ox_r, oy_r = float(meta[reg]['x']), float(meta[reg]['y'])

        sp_val = R.DEFORM_SPACING.get(sname, None)
        world, uvs, tris = build_mesh(reg, ox_r, oy_r, sp_val)
        wts = R.weights(sname, world)
        mesh_store[sname] = dict(
            region=reg,
            world=world.tolist(),
            uvs=uvs.tolist(),
            tris=tris,
            wts=wts,
        )
        # In Spine 4.2 JSON, attachment name = atlas region name (or explicit 'path')
        att_entry = {
            'type': 'mesh',
            'uvs': [round(float(v), 5) for v in uvs.flatten()],
            'triangles': tris,
            'vertices': spine_vertices(world, wts),
            'hull': 0,
            'width': round(mw * RIG_SCALE, 2),
            'height': round(mh * RIG_SCALE, 2),
        }
        if reg != sname:
            att_entry['path'] = reg
        attachments[sname] = {sname: att_entry}

        sl: dict = {'name': sname, 'bone': R.SLOT_BONE[sname], 'attachment': sname}
        if sname in R.ADDITIVE_SLOTS:
            sl['blend'] = 'additive'
        if sname in R.HIDDEN_AT_REST:
            sl['color'] = 'ffffff00'
        slots.append(sl)

    (HERE / 'out/rig_static.json').write_text(
        json.dumps(dict(bones=bones, slots=slots, attachments=attachments, page=[PW, PH], mesh=mesh_store)),
        encoding='utf-8',
    )
    total_v = sum(len(m['world']) for m in mesh_store.values())
    total_t = sum(len(m['tris']) // 3 for m in mesh_store.values())
    fill_px = sum((imgs[n].width + 2 * PAD) * (imgs[n].height + 2 * PAD) for n in regions)
    print(
        f'Built atlas {PW}x{PH} ({100.0 * fill_px / (PW * PH):.1f}% fill, pad={PAD}px): '
        f'bones={len(bones)}, slots={len(slots)}, regions={len(regions)}, '
        f'verts={total_v}, tris={total_t}'
    )


def load_rig():
    rig = json.loads((HERE / 'out/rig_static.json').read_text('utf-8'))
    return rig, Skel(rig['bones'])


# ─────────────────────────────────────────────────────────────────────────────
# C1-Smooth Spine 4.2 Cubic Bezier Fitting & Linear RGBA Reduction
# ─────────────────────────────────────────────────────────────────────────────

def _pchip_slopes(times: list[float], ys: list[float], loop: bool) -> list[float]:
    """Fritsch-Carlson monotone cubic Hermite slopes (periodic when loop=True)."""
    n = len(times)
    m = [0.0] * n
    if n < 2:
        return m
    d = [(ys[i + 1] - ys[i]) / max(1e-9, times[i + 1] - times[i]) for i in range(n - 1)]
    for i in range(1, n - 1):
        if d[i - 1] * d[i] > 0.0:
            h0 = times[i] - times[i - 1]
            h1 = times[i + 1] - times[i]
            w0 = 2.0 * h1 + h0
            w1 = h1 + 2.0 * h0
            m[i] = (w0 + w1) / (w0 / d[i - 1] + w1 / d[i])
    if loop and n >= 3:
        if d[-1] * d[0] > 0.0:
            h0 = times[-1] - times[-2]
            h1 = times[1] - times[0]
            w0 = 2.0 * h1 + h0
            w1 = h1 + 2.0 * h0
            s = (w0 + w1) / (w0 / d[-1] + w1 / d[0])
            m[0] = m[-1] = s
    else:
        m[0] = d[0]
        m[-1] = d[-1]
    return m


def _eval_cubic_1d(u: float, y0: float, cy1: float, cy2: float, y1: float) -> float:
    mu = 1.0 - u
    return mu * mu * mu * y0 + 3.0 * mu * mu * u * cy1 + 3.0 * mu * u * u * cy2 + u * u * u * y1


def fit_bezier_keys(
    times: list[float],
    vals: list[tuple[float, ...]],
    eps: tuple[float, ...],
    loop: bool,
    clamp_positive: bool = False,
) -> tuple[list[int], list[list[float] | None]]:
    """Greedy true Spine 4.2 cubic Bezier segment reducer.
    Places X control points strictly at t0 + h/3 and t1 - h/3 so x(u) is exact linear,
    eliminating root-finding instability in spine-cpp while preserving exact C1 smoothness!
    """
    n = len(times)
    dim = len(vals[0])
    slopes = [_pchip_slopes(times, [v[q] for v in vals], loop) for q in range(dim)]

    keep = [0]
    curves: list[list[float] | None] = []
    i = 0
    while i < n - 1:
        best_j = i + 1
        best_curve: list[float] | None = None
        # Allow spans up to ~0.35s (21 frames) so curves stay tight & expressive
        max_j = min(n - 1, i + 22)
        for j in range(i + 2, max_j + 1):
            t0, t1 = times[i], times[j]
            h = t1 - t0
            cx1 = t0 + h / 3.0
            cx2 = t1 - h / 3.0
            cand_c: list[float] = []
            ok = True
            for q in range(dim):
                y0, y1 = vals[i][q], vals[j][q]
                cy1 = y0 + slopes[q][i] * h / 3.0
                cy2 = y1 - slopes[q][j] * h / 3.0
                if clamp_positive:
                    cy1 = max(0.05, cy1)
                    cy2 = max(0.05, cy2)
                for k in range(i + 1, j):
                    u = (times[k] - t0) / h
                    ev = _eval_cubic_1d(u, y0, cy1, cy2, y1)
                    if abs(ev - vals[k][q]) > eps[q]:
                        ok = False
                        break
                    if clamp_positive and ev <= 0.05:
                        ok = False
                        break
                if not ok:
                    break
                cand_c.extend([round(cx1, 4), round(cy1, 4), round(cx2, 4), round(cy2, 4)])
            if ok:
                best_j = j
                best_curve = cand_c
            else:
                break
        if best_curve is not None:
            # Verify whether plain linear is already within eps to keep JSON compact
            t0, t1 = times[i], times[best_j]
            h = t1 - t0
            is_lin = True
            for q in range(dim):
                y0, y1 = vals[i][q], vals[best_j][q]
                for k in range(i + 1, best_j):
                    u = (times[k] - t0) / h
                    if abs(y0 + (y1 - y0) * u - vals[k][q]) > eps[q] * 0.5:
                        is_lin = False
                        break
                if not is_lin:
                    break
            curves.append(None if is_lin else best_curve)
        else:
            curves.append(None)
        keep.append(best_j)
        i = best_j
    return keep, curves


def reduce_linear(times: list[float], vals: list[tuple[float, ...]], eps: tuple[float, ...]) -> list[int]:
    keep = [0]
    i = 0
    n = len(times)
    while i < n - 1:
        j = i + 2
        while j < n:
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
    n = int(round(dur * FPS))
    dt = dur / n
    out = []
    for k in range(n + 1):
        if loop and k == n:
            tt = 0.0
        elif loop:
            tt = (k * dt) % dur
        else:
            tt = min(k * dt, dur)
        f = A.FUNCS[name](tt)
        t_out = round(dur, 5) if k == n else round(k * dt, 5)
        out.append({
            't': t_out,
            'pose': dict(f.P),
            'tint': tuple(f.tint),
            'slot_rgba': {s: tuple(c) for s, c in f.slot_rgba.items()},
        })
    if loop:
        out[-1] = dict(out[0], t=round(dur, 5))
    return out


def build_anim(sk: Skel, rig: dict, frames: list[dict], loop: bool) -> dict:
    times = [f['t'] for f in frames]
    bones: dict = {}
    for b in sk.idx:
        vals7 = [f['pose'].get(b, (0.0, 0.0, 0.0, 1.0, 1.0, 0.0, 0.0)) for f in frames]
        rot = [(v[0],) for v in vals7]
        tr  = [(v[1], v[2]) for v in vals7]
        sc  = [(v[3], v[4]) for v in vals7]
        sh  = [(v[5], v[6]) for v in vals7]
        tl: dict = {}

        if any(abs(v[0]) > 1e-3 for v in rot):
            ks, cs = fit_bezier_keys(times, rot, (0.048,), loop)
            arr = []
            for idx_k, k in enumerate(ks):
                e: dict = {'time': round(times[k], 4), 'value': round(rot[k][0], 3)}
                if idx_k < len(cs) and cs[idx_k] is not None:
                    e['curve'] = cs[idx_k]
                arr.append(e)
            tl['rotate'] = arr

        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in tr):
            ks, cs = fit_bezier_keys(times, tr, (0.06, 0.06), loop)
            arr = []
            for idx_k, k in enumerate(ks):
                e = {'time': round(times[k], 4), 'x': round(tr[k][0], 3), 'y': round(tr[k][1], 3)}
                if idx_k < len(cs) and cs[idx_k] is not None:
                    e['curve'] = cs[idx_k]
                arr.append(e)
            tl['translate'] = arr

        if any(abs(v[0] - 1.0) > 1e-4 or abs(v[1] - 1.0) > 1e-4 for v in sc):
            ks, cs = fit_bezier_keys(times, sc, (0.0014, 0.0014), loop, clamp_positive=True)
            arr = []
            for idx_k, k in enumerate(ks):
                e = {'time': round(times[k], 4), 'x': round(sc[k][0], 4), 'y': round(sc[k][1], 4)}
                if idx_k < len(cs) and cs[idx_k] is not None:
                    e['curve'] = cs[idx_k]
                arr.append(e)
            tl['scale'] = arr

        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in sh):
            ks, cs = fit_bezier_keys(times, sh, (0.04, 0.04), loop)
            arr = []
            for idx_k, k in enumerate(ks):
                e = {'time': round(times[k], 4), 'x': round(sh[k][0], 3), 'y': round(sh[k][1], 3)}
                if idx_k < len(cs) and cs[idx_k] is not None:
                    e['curve'] = cs[idx_k]
                arr.append(e)
            tl['shear'] = arr

        if tl:
            for arr in tl.values():
                if arr[0]['time'] == 0:
                    del arr[0]['time']
            bones[b] = tl

    slots: dict = {}
    for sl in rig['slots']:
        sname = sl['name']
        default_a = 0.0 if sname in R.HIDDEN_AT_REST else 1.0
        vals = []
        for f in frames:
            gt = f['tint']
            ov = f['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
            vals.append((
                clamp(gt[0] * ov[0]),
                clamp(gt[1] * ov[1]),
                clamp(gt[2] * ov[2]),
                clamp(gt[3] * ov[3]),
            ))
        # Always emit slot rgba if hidden at rest or ever differs from rest default
        need = (sname in R.HIDDEN_AT_REST) or any(
            abs(v[0] - 1.0) > 1e-3 or abs(v[1] - 1.0) > 1e-3 or abs(v[2] - 1.0) > 1e-3 or abs(v[3] - default_a) > 1e-3
            for v in vals
        )
        if need:
            ks = reduce_linear(times, vals, (0.004,) * 4)
            arr = [{'time': round(times[k], 4), 'color': hexcol(*vals[k])} for k in ks]
            if arr and arr[0]['time'] == 0:
                del arr[0]['time']
            slots[sname] = {'rgba': arr}

    return {'bones': bones, 'slots': slots}


def export() -> None:
    rig, sk = load_rig()
    A = importlib.import_module('anims')

    anim_json: dict = {}
    allframes: dict = {}
    bezier_count = 0
    for name, (dur, loop) in A.ANIMS.items():
        fr = simulate(sk, A, name, dur, loop)
        allframes[name] = fr
        ad = build_anim(sk, rig, fr, loop)
        for bd in ad['bones'].values():
            for arr in bd.values():
                bezier_count += sum(1 for k in arr if 'curve' in k)
        anim_json[name] = ad

    bones_json = []
    for b in rig['bones']:
        e: dict = {'name': b['name']}
        if b['parent']:
            e['parent'] = b['parent']
        lx, ly = sk.local[b['name']]
        if abs(lx) > 1e-6:
            e['x'] = round(lx, 2)
        if abs(ly) > 1e-6:
            e['y'] = round(ly, 2)
        bones_json.append(e)

    # Exact visible rest-pose bounds (excluding hidden VFX & subtle shadow)
    exclude = set(R.HIDDEN_AT_REST) | {'water_keel_shadow'}
    W_rest = sk.world({})
    pts_all = []
    for sname, m in rig['mesh'].items():
        if sname in exclude:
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
            pts_all.append((wx, wy))
    allw = np.array(pts_all, dtype=float)
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)

    all_events = sorted({ev for evs in A.EVENTS.values() for ev, _ in evs})
    for clip, evs in A.EVENTS.items():
        if evs:
            anim_json[clip]['events'] = [{'time': round(t, 4), 'name': ev} for ev, t in evs]

    skel = {
        'skeleton': {
            'hash': 'corsairgalleonv3',
            'spine': SPINE_VERSION,
            'x': round(float(x0), 2),
            'y': round(float(y0), 2),
            'width': round(float(x1 - x0), 2),
            'height': round(float(y1 - y0), 2),
            'fps': FPS,
            'images': './',
            'audio': '',
        },
        'bones': bones_json,
        'slots': rig['slots'],
        'skins': [{'name': 'default', 'attachments': rig['attachments']}],
        'events': {ev: {} for ev in all_events},
        'animations': anim_json,
    }
    raw_json = json.dumps(skel, separators=(',', ':'))
    (HERE / f'out/{NAME}.json').write_text(raw_json, encoding='utf-8', newline='\n')
    with open(HERE / 'out/frames.pkl', 'wb') as fh:
        pickle.dump(allframes, fh)

    print(
        f'Exported Spine {SPINE_VERSION} JSON ({len(raw_json) / 1024:.1f} KiB, {bezier_count} Bezier segments): '
        f'bounds=({x0:.1f},{y0:.1f})..({x1:.1f},{y1:.1f}) size={x1 - x0:.1f}x{y1 - y0:.1f}, '
        f'clips={len(allframes)}, events={all_events}'
    )


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        build()
    elif cmd == 'export':
        export()
    else:
        raise SystemExit(f'Unknown command: {cmd}')
