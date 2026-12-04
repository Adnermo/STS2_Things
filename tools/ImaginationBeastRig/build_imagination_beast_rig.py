"""Spine 4.2.0 Fluid-Swimming Cetacean Rig Builder, 60Hz Validator & 16-Frame Sheet Renderer
for the Act 3 Journey Boss: 想象之兽 (Beast of Imagination).

V3 AAA Overhaul (Dramatic Silhouettes, 12-Principle Weight, Squash/Stretch & Native ARROW_HIT):
  - Bi-directional Thoracic Center-of-Buoyancy Skeleton (`40` bones = 39 cetacean/ribbon/star bones + `ARROW_HIT`):
      body_root -> spine_chest (center of mass!)
        Forward:  spine_neck -> spine_head -> jaw_bone (with mandibular glide & crisp bite clench!) + eye_bone
        Backward: spine_mid -> spine_lumbar -> tail_peduncle -> tail_stock -> tail_fluke_u / tail_fluke_d
        Wings:    3-bone flexing near pectoral wing (`fin_near_root -> mid -> tip`)
                  2-bone flexing far pectoral fin (`fin_far_root -> tip`)
        Ribbons:  Three 6-bone silky Van Gogh slipstream paint ribbons (18 ribbon bones!)
        Target:   `ARROW_HIT` (child of `spine_chest` at local x=127.5, y=-10.43) + `ARROW_HIT_BACK`/`ARROW_HIT_FRONT`
  - 15 distinct animation clips (14 existing + new `twin_cleave` for Collage SCISSOR_SNIP & Picasso PERSPECTIVE_CLEAVE):
      Strong anticipation coils, dramatic body lunges/breaches/tail-whips, crisp 2-3 frame impact holds,
      volume-preserving squash & stretch, luminous throat/star pulses, and ZERO 60Hz triangle inversions!
  - 60 FPS dense sampling with `default_mix = 0.15` for snappy combat attacks and silky idle returns.

Outputs (100% Godot 4.5.1 + Spine 4.2.0 conformant):
  - STS2_Things/animations/monsters/imagination_beast/imagination_beast.{png,atlas,spatlas,spjson}
  - STS2_Things/animations/monsters/imagination_beast/imagination_beast_skel_data.tres
  - Contact sheet: imagination_beast_rig_16frame_sheet_v3.png (+ work/imagination_beast_rig_16frame_sheet.png)
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

import extract_parts

HERE = Path(__file__).resolve().parent
WORK = HERE / "work"
PARTS_DIR = WORK / "parts"
REPO_ROOT = HERE.parents[1]
OUT_DIR = REPO_ROOT / "STS2_Things" / "animations" / "monsters" / "imagination_beast"
CONTACT_SHEET_ARTIFACT = Path(
    r"C:\Users\adner\.gemini\antigravity\brain\617b83e9-9264-46d2-a8e3-0d5609f9c279\imagination_beast_rig_16frame_sheet_v3.png"
)
CONTACT_SHEET_LOCAL = WORK / "imagination_beast_rig_16frame_sheet.png"

FPS = 60
IDLE_DUR = 3.60
IMG_CX = 700.0
IMG_CY = 397.0
SPINE_CENTER_Y = 610.0  # At scene scale 0.56 -> Godot center y ≈ -341, hovering cleanly above floor y=0!


def clamp(v: float, lo: float, hi: float) -> float:
    return lo if v < lo else (hi if v > hi else v)


def smoothstep(e0: float, e1: float, x: float) -> float:
    t = clamp((x - e0) / max(e1 - e0, 1e-9), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def smootherstep(e0: float, e1: float, x: float) -> float:
    t = clamp((x - e0) / max(e1 - e0, 1e-9), 0.0, 1.0)
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)


def bell(t: float, t0: float, tp: float, t1: float) -> float:
    if t <= t0 or t >= t1:
        return 0.0
    if t <= tp:
        return smootherstep(t0, tp, t)
    return 1.0 - smootherstep(tp, t1, t)


def asym_pulse(t: float, t0: float, tp: float, t1: float, rise_pow: float = 2.1, fall_pow: float = 1.65) -> float:
    """Asymmetric organic impulse: snappy whip acceleration into `tp`, lingering fluid settle out to `t1`."""
    if t <= t0 or t >= t1:
        return 0.0
    if t <= tp:
        u = clamp((t - t0) / max(tp - t0, 1e-9), 0.0, 1.0)
        # Smooth ease-in-out warped toward fast snap near peak
        s = u * u * (3.0 - 2.0 * u)
        return s ** (rise_pow * 0.65)
    v = clamp((t - tp) / max(t1 - tp, 1e-9), 0.0, 1.0)
    return (1.0 - v) ** fall_pow * (1.0 + 0.55 * v * (1.0 - v))


def impact_pulse(
    t: float,
    t0: float,
    tp: float,
    t1: float,
    hold: float = 0.038,
    rise_pow: float = 3.0,
    fall_pow: float = 1.75,
) -> float:
    """AAA combat impact curve: explosive snap into `tp`, crisp 2-3 frame hit-hold `[tp, tp+hold]`, weighty settle."""
    if t <= t0 or t >= t1:
        return 0.0
    if t < tp:
        u = clamp((t - t0) / max(tp - t0, 1e-9), 0.0, 1.0)
        s = u * u * (3.0 - 2.0 * u)
        return s ** (rise_pow * 0.65)
    t_rel = min(tp + hold, t1 - 1e-4)
    if t <= t_rel:
        return 1.0
    v = clamp((t - t_rel) / max(t1 - t_rel, 1e-9), 0.0, 1.0)
    return (1.0 - v) ** fall_pow * (1.0 + 0.45 * v * (1.0 - v))


def damped_rebound(t: float, t_hit: float, dur: float, cycles: float = 1.15, decay: float = 3.2) -> float:
    """Elastic underwater follow-through overshoot & damped settling wave right after an impact."""
    if t <= t_hit or t >= t_hit + dur:
        return 0.0
    u = clamp((t - t_hit) / max(dur, 1e-9), 0.0, 1.0)
    env = math.exp(-decay * u) * (1.0 - smoothstep(0.70, 1.0, u))
    return math.sin(u * math.tau * cycles) * env


def asym_blink(t: float, t_start: float, t_shut: float, t_open: float) -> float:
    """Realistic cetacean blink: crisp eyelid close (`0.09s`), dreamy slow opening (`0.25s`)."""
    if t <= t_start or t >= t_open:
        return 0.0
    if t <= t_shut:
        return smoothstep(t_start, t_shut, t) ** 0.75
    u = clamp((t - t_shut) / max(t_open - t_shut, 1e-9), 0.0, 1.0)
    return (1.0 - smoothstep(0.0, 1.0, u)) ** 1.35


def px_to_spine_pt(ix: float, iy: float) -> tuple[float, float]:
    return (float(ix - IMG_CX), float(SPINE_CENTER_Y + (IMG_CY - iy)))


def px_to_spine_arr(pts_px: np.ndarray) -> np.ndarray:
    return np.column_stack([pts_px[:, 0] - IMG_CX, SPINE_CENTER_Y + (IMG_CY - pts_px[:, 1])])


def hexcol(r: float, g: float, b: float, a: float) -> str:
    ri = int(clamp(round(r * 255.0), 0, 255))
    gi = int(clamp(round(g * 255.0), 0, 255))
    bi = int(clamp(round(b * 255.0), 0, 255))
    ai = int(clamp(round(a * 255.0), 0, 255))
    return f"{ri:02x}{gi:02x}{bi:02x}{ai:02x}"


# ==============================================================================
# Spine 4.2.0 Mesh, Atlas Packing & Builder Infrastructure
# ==============================================================================
def build_grid_mesh(im: Image.Image, spacing: int = 18) -> tuple[np.ndarray, np.ndarray, list[int]]:
    al = np.array(im.convert("RGBA"))[:, :, 3]
    h, w = al.shape
    xs = sorted(set([int(v) for v in np.arange(0, w, spacing)] + [w]))
    ys = sorted(set([int(v) for v in np.arange(0, h, spacing)] + [h]))
    occ = cv2.dilate((al > 2).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    vid: dict[tuple[int, int], int] = {}
    verts: list[tuple[int, int]] = []
    tris: list[int] = []

    def V(i: int, j: int) -> int:
        if (i, j) not in vid:
            vid[(i, j)] = len(verts)
            verts.append((xs[i], ys[j]))
        return vid[(i, j)]

    for j in range(len(ys) - 1):
        y0, y1 = ys[j], ys[j + 1]
        for i in range(len(xs) - 1):
            x0, x1 = xs[i], xs[i + 1]
            sub = occ[y0:y1, x0:x1]
            if not sub.any():
                continue
            sh, sw = sub.shape
            yy_l, xx_l = np.mgrid[0:sh, 0:sw]
            m_ur = (xx_l * sh >= yy_l * sw)
            m_ll = (xx_l * sh <= yy_l * sw)
            if (sub & m_ur).any():
                a, b, c = V(i, j), V(i + 1, j), V(i + 1, j + 1)
                tris += [a, b, c]
            if (sub & m_ll).any():
                a, c, d = V(i, j), V(i + 1, j + 1), V(i, j + 1)
                tris += [a, c, d]

    verts_arr = np.array(verts, dtype=np.float64)
    uvs = np.column_stack([verts_arr[:, 0] / w, verts_arr[:, 1] / h])
    return verts_arr, uvs, tris


def build_quad_mesh(im: Image.Image) -> tuple[np.ndarray, np.ndarray, list[int]]:
    al = np.array(im.convert("RGBA"))[:, :, 3]
    h, w = al.shape
    ys, xs = np.where(al > 2)
    if len(xs) == 0:
        x0, y0, x1, y1 = 0, 0, w, h
    else:
        x0 = max(0, int(xs.min()) - 1)
        y0 = max(0, int(ys.min()) - 1)
        x1 = min(w, int(xs.max()) + 2)
        y1 = min(h, int(ys.max()) + 2)
    verts_arr = np.array([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], dtype=np.float64)
    uvs = np.column_stack([verts_arr[:, 0] / w, verts_arr[:, 1] / h])
    return verts_arr, uvs, [0, 1, 2, 0, 2, 3]


def encode_weighted_vertices(
    world_spine_pts: np.ndarray,
    weights_per_vert: list[list[tuple[int, float]]],
    bone_setup_spine: dict[int, tuple[float, float]],
) -> list:
    out: list = []
    for p, wl in zip(world_spine_pts, weights_per_vert):
        s = sum(w for _, w in wl)
        norm_wl = [(bi, w / s) for bi, w in wl]
        out.append(len(norm_wl))
        rounded = [round(float(w), 4) for _, w in norm_wl]
        diff = round(1.0 - sum(rounded), 4)
        if abs(diff) > 1e-6:
            max_i = int(np.argmax(rounded))
            rounded[max_i] = round(rounded[max_i] + diff, 4)
        for (b_idx, _), rw in zip(norm_wl, rounded):
            bx, by = bone_setup_spine[b_idx]
            out += [b_idx, round(float(p[0] - bx), 2), round(float(p[1] - by), 2), rw]
    return out


def reduce_keys(times: list[float], vals: list[tuple[float, ...]], eps: tuple[float, ...]) -> list[int]:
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


def pack_atlas(name: str, images: dict[str, Image.Image], out_dir: Path) -> tuple[str, int, int, dict[str, tuple[int, int]]]:
    PAD = 3

    def try_pack(pw: int, ph: int):
        rects = {}
        x = y = shelf = 0
        for key in sorted(images, key=lambda k: (-images[k].height, -images[k].width)):
            w, h = images[key].width + 2 * PAD, images[key].height + 2 * PAD
            if x + w > pw:
                x = 0
                y += shelf
                shelf = 0
            if y + h > ph:
                return None
            rects[key] = (x + PAD, y + PAD)
            x += w
            shelf = max(shelf, h)
        return rects

    rects = None
    PW = PH = 2048
    for PW, PH in [(1024, 1024), (2048, 1024), (2048, 1536), (2048, 2048)]:
        rects = try_pack(PW, PH)
        if rects is not None:
            break
    assert rects is not None, f"Atlas overflow (> 2048x2048) for {name}!"

    page = Image.new("RGBA", (PW, PH), (0, 0, 0, 0))
    for key, (rx, ry) in rects.items():
        page.paste(images[key], (rx, ry))

    # Color bleed into transparent padding (prevents dark linear-filtering halo in Godot!)
    P = np.array(page, dtype=np.float32)
    known = P[:, :, 3] > 0
    col = P[:, :, :3].copy()
    for _ in range(6):
        k = cv2.dilate(known.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
        new = k & (~known)
        if not new.any():
            break
        s = cv2.blur(col * known[:, :, None], (3, 3))
        c = cv2.blur(known.astype(np.float32), (3, 3))
        col[new] = s[new] / np.maximum(c[new, None], 1e-6)
        known = k
    P[:, :, :3] = col

    out_dir.mkdir(parents=True, exist_ok=True)
    Image.fromarray(np.clip(P, 0, 255).astype(np.uint8), mode="RGBA").save(out_dir / f"{name}.png", optimize=True)

    lines = [f"{name}.png", f"size: {PW},{PH}", "format: RGBA8888", "filter: Linear,Linear", "repeat: none"]
    for key, (rx, ry) in rects.items():
        w, h = images[key].size
        lines += [key, "  rotate: false", f"  xy: {rx}, {ry}", f"  size: {w}, {h}", f"  orig: {w}, {h}", "  offset: 0, 0", "  index: -1"]
    atlas_text = "\n".join(lines) + "\n"
    (out_dir / f"{name}.atlas").write_text(atlas_text, encoding="utf-8", newline="\n")
    spatlas = {
        "source_path": f"res://STS2_Things/animations/monsters/{name}/{name}.atlas",
        "atlas_data": atlas_text,
        "normal_texture_prefix": "n",
        "specular_texture_prefix": "s",
    }
    (out_dir / f"{name}.spatlas").write_text(json.dumps(spatlas, indent=2), encoding="utf-8", newline="\n")
    return atlas_text, PW, PH, rects


def write_skel_data_tres(name: str, out_dir: Path, default_mix: float = 0.15) -> None:
    tres = (
        '[gd_resource type="SpineSkeletonDataResource" load_steps=3 format=3]\n\n'
        f'[ext_resource type="SpineAtlasResource" path="res://STS2_Things/animations/monsters/{name}/{name}.spatlas" id="1_atlas"]\n'
        f'[ext_resource type="SpineSkeletonFileResource" path="res://STS2_Things/animations/monsters/{name}/{name}.spjson" id="2_skeleton"]\n\n'
        '[resource]\n'
        'atlas_res = ExtResource("1_atlas")\n'
        'skeleton_file_res = ExtResource("2_skeleton")\n'
        f'default_mix = {default_mix}\n'
    )
    (out_dir / f"{name}_skel_data.tres").write_text(tres, encoding="utf-8", newline="\n")


class SpineBuilder:
    def __init__(self, name: str):
        self.name = name
        self.bones: list[dict] = []
        self.bone_idx: dict[str, int] = {}
        self.bone_world: dict[int, tuple[float, float]] = {}
        self.slots: list[dict] = []
        self.attachments: dict[str, dict] = {}
        self.events: dict[str, dict] = {}
        self.animations: dict[str, dict] = {}

    def add_bone(self, name: str, parent: str | None, wx: float, wy: float) -> int:
        idx = len(self.bones)
        if parent is None:
            lx, ly = wx, wy
        else:
            pidx = self.bone_idx[parent]
            px, py = self.bone_world[pidx]
            lx, ly = wx - px, wy - py
        b: dict = {"name": name}
        if parent is not None:
            b["parent"] = parent
        if abs(lx) > 1e-3:
            b["x"] = round(float(lx), 2)
        if abs(ly) > 1e-3:
            b["y"] = round(float(ly), 2)
        self.bones.append(b)
        self.bone_idx[name] = idx
        self.bone_world[idx] = (float(wx), float(wy))
        return idx

    def add_slot_mesh(
        self,
        slot_name: str,
        region_name: str,
        default_bone: str,
        im: Image.Image,
        world_spine_pts: np.ndarray,
        uvs: np.ndarray,
        tris: list[int],
        weights_per_vert: list[list[tuple[int, float]]],
        color: str | None = None,
        blend: str | None = None,
    ) -> None:
        sl: dict = {"name": slot_name, "bone": default_bone, "attachment": slot_name}
        if color is not None:
            sl["color"] = color
        if blend is not None:
            sl["blend"] = blend
        self.slots.append(sl)
        att = {
            "type": "mesh",
            "path": region_name,
            "uvs": [round(float(v), 5) for v in uvs.flatten()],
            "triangles": tris,
            "vertices": encode_weighted_vertices(world_spine_pts, weights_per_vert, self.bone_world),
            "hull": 0,
            "width": im.width,
            "height": im.height,
        }
        self.attachments[slot_name] = {slot_name: att}

    def add_empty_slot(self, slot_name: str, bone_name: str) -> None:
        """Add an attachment-less target/socket slot (e.g. ARROW_HIT_BACK / ARROW_HIT_FRONT)."""
        self.slots.append({"name": slot_name, "bone": bone_name})

    def add_event(self, event_name: str) -> None:
        self.events[event_name] = {}

    def sample_animation(
        self,
        anim_name: str,
        duration: float,
        loop: bool,
        eval_fn,
        events: list[tuple[float, str]] | None = None,
    ) -> None:
        n_steps = max(2, int(round(duration * FPS)))
        times = [round(i * duration / n_steps, 5) for i in range(n_steps + 1)]
        frames_bones = []
        frames_slots = []
        for i, t in enumerate(times):
            tt = 0.0 if (loop and i == n_steps) else t
            bp, sc = eval_fn(tt)
            frames_bones.append(bp)
            frames_slots.append(sc)

        all_bone_names: set[str] = set()
        for bp in frames_bones:
            all_bone_names.update(bp.keys())
        all_slot_names: set[str] = set()
        for sc in frames_slots:
            all_slot_names.update(sc.keys())

        bone_tls = {}
        for bname in sorted(all_bone_names):
            rots = [(bp.get(bname, (0.0, 0.0, 0.0, 1.0, 1.0))[0],) for bp in frames_bones]
            trs = [bp.get(bname, (0.0, 0.0, 0.0, 1.0, 1.0))[1:3] for bp in frames_bones]
            scs = [bp.get(bname, (0.0, 0.0, 0.0, 1.0, 1.0))[3:5] for bp in frames_bones]
            tl = {}
            if any(abs(v[0]) > 1e-3 for v in rots):
                ks = reduce_keys(times, rots, (0.035,))
                tl["rotate"] = [{"time": round(times[k], 4), "value": round(rots[k][0], 3)} for k in ks]
            if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in trs):
                ks = reduce_keys(times, trs, (0.045, 0.045))
                tl["translate"] = [{"time": round(times[k], 4), "x": round(trs[k][0], 2), "y": round(trs[k][1], 2)} for k in ks]
            if any(abs(v[0] - 1.0) > 1e-4 or abs(v[1] - 1.0) > 1e-4 for v in scs):
                ks = reduce_keys(times, scs, (0.0006, 0.0006))
                tl["scale"] = [{"time": round(times[k], 4), "x": round(scs[k][0], 4), "y": round(scs[k][1], 4)} for k in ks]
            if tl:
                for arr in tl.values():
                    if arr[0]["time"] == 0:
                        del arr[0]["time"]
                bone_tls[bname] = tl

        slot_tls = {}
        for sname in sorted(all_slot_names):
            cols = [sc.get(sname, (1.0, 1.0, 1.0, 1.0)) for sc in frames_slots]
            if all(abs(c[0] - 1.0) < 1e-3 and abs(c[1] - 1.0) < 1e-3 and abs(c[2] - 1.0) < 1e-3 and abs(c[3] - 1.0) < 1e-3 for c in cols):
                continue
            ks = reduce_keys(times, cols, (0.010, 0.010, 0.010, 0.010))
            arr = [{"time": round(times[k], 4), "color": hexcol(*cols[k])} for k in ks]
            if arr[0]["time"] == 0:
                del arr[0]["time"]
            slot_tls[sname] = {"rgba": arr}

        anim_obj: dict = {}
        if bone_tls:
            anim_obj["bones"] = bone_tls
        if slot_tls:
            anim_obj["slots"] = slot_tls
        if events:
            anim_obj["events"] = [{"time": round(et, 4), "name": en} for et, en in events]
            for _, en in events:
                self.add_event(en)
        self.animations[anim_name] = anim_obj

    def export(self, atlas_images: dict[str, Image.Image], out_dir: Path, default_mix: float = 0.15, animations_only: bool = False) -> tuple[dict, int, int, dict]:
        spjson_path = out_dir / f"{self.name}.spjson"
        if animations_only and spjson_path.exists():
            # Preserve existing bones, slots, ALL 6 multi-page skins & .atlas/.spatlas untouched; update animations/events only!
            spjson = json.loads(spjson_path.read_text(encoding="utf-8"))
            spjson["animations"] = self.animations
            if self.events:
                spjson["events"] = self.events
            spjson_path.write_text(json.dumps(spjson, separators=(",", ":")), encoding="utf-8", newline="\n")
            skin_names = [s["name"] for s in spjson.get("skins", [])]
            print(f"UPDATED ANIMATIONS ONLY {self.name}: skins_preserved={skin_names}, anims={len(self.animations)}")
            return spjson, 2048, 1024, {}

        existing_extra_skins = []
        if spjson_path.exists():
            try:
                old = json.loads(spjson_path.read_text(encoding="utf-8"))
                existing_extra_skins = [s for s in old.get("skins", []) if s.get("name") != "default"]
            except Exception:
                existing_extra_skins = []

        _, pw, ph, rects = pack_atlas(self.name, atlas_images, out_dir)
        spjson: dict = {
            "skeleton": {
                "hash": f"sts2_things_{self.name}_v4_sonic",
                "spine": "4.2.0",
                "x": -720,
                "y": 0,
                "width": 1440,
                "height": 1060,
                "images": "./",
            },
            "bones": self.bones,
            "slots": self.slots,
            "skins": [{"name": "default", "attachments": self.attachments}] + existing_extra_skins,
            "animations": self.animations,
        }
        if self.events:
            spjson["events"] = self.events
        spjson_path.write_text(json.dumps(spjson, separators=(",", ":")), encoding="utf-8", newline="\n")
        write_skel_data_tres(self.name, out_dir, default_mix=default_mix)
        print(f"EXPORTED {self.name}: atlas={pw}x{ph}, bones={len(self.bones)}, slots={len(self.slots)}, skins={len(spjson['skins'])}, anims={len(self.animations)}")
        return spjson, pw, ph, rects


# ==============================================================================
# Whale 7-Node Spine + Flexible 3-Bone Fin & 2-Bone Far-Fin Skinning
# ==============================================================================
SPINE_POLY_PX = np.array([
    [355.0, 402.0],   # 0: spine_head
    [495.0, 378.0],   # 1: spine_neck
    [635.0, 368.0],   # 2: spine_chest (center of buoyancy!)
    [785.0, 352.0],   # 3: spine_mid
    [935.0, 400.0],   # 4: spine_lumbar
    [1062.0, 386.0],  # 5: tail_peduncle
    [1146.0, 316.0],  # 6: tail_stock
    [1172.0, 260.0],  # 7: fluke fork apex
], dtype=np.float64)


_SPINE_SAMPLES_U = np.linspace(0.0, float(len(SPINE_POLY_PX) - 1), 141)
_SPINE_SAMPLES_XY = np.array([
    SPINE_POLY_PX[min(int(u), len(SPINE_POLY_PX) - 2)] * (1.0 - (u - min(int(u), len(SPINE_POLY_PX) - 2)))
    + SPINE_POLY_PX[min(int(u), len(SPINE_POLY_PX) - 2) + 1] * (u - min(int(u), len(SPINE_POLY_PX) - 2))
    for u in _SPINE_SAMPLES_U
], dtype=np.float64)


def project_to_spine_u(ix: float, iy: float) -> float:
    """C-infinity smooth softmin projection onto the 7-segment whale centerline (ZERO medial-axis jump!)."""
    d = np.hypot(_SPINE_SAMPLES_XY[:, 0] - ix, _SPINE_SAMPLES_XY[:, 1] - iy)
    d_min = float(d.min())
    w = np.exp(-(d - d_min) / 22.0)
    return float(np.dot(w, _SPINE_SAMPLES_U) / max(float(w.sum()), 1e-12))


def compute_torso_weights(
    verts_full_px: np.ndarray,
    bidx: dict[str, int],
) -> list[list[tuple[int, float]]]:
    """Compute C1-continuous 9-bone weights for `torso_mesh` (7 spine nodes + 2 forked flukes):
    - Front cranium/eye/upper-teeth (ix <= 474): 100% spine_head (ZERO eye/jaw drift!)
    - Neck -> Chest -> Mid -> Lumbar -> Peduncle -> Tail Stock: silky Gaussian blend (`sigma = 0.85`)
    - Forked crescent tail flukes: radial notch-safe C1 blend into `tail_fluke_u` / `tail_fluke_d`.
    """
    spine_ids = [
        bidx["spine_head"],
        bidx["spine_neck"],
        bidx["spine_chest"],
        bidx["spine_mid"],
        bidx["spine_lumbar"],
        bidx["tail_peduncle"],
        bidx["tail_stock"],
    ]
    id_fu = bidx["tail_fluke_u"]
    id_fd = bidx["tail_fluke_d"]
    out: list[list[tuple[int, float]]] = []

    for ix, iy in verts_full_px:
        fx, fy = float(ix), float(iy)
        if fx <= 474.0:
            out.append([(spine_ids[0], 1.0)])
            continue

        u = clamp(project_to_spine_u(fx, fy), 0.0, 6.6)
        sigma = 0.85
        raw_sp = [math.exp(-0.5 * ((u - k) / sigma) ** 2) for k in range(7)]
        s_sp = sum(raw_sp)
        w_sp = [r / s_sp for r in raw_sp]
        if u > 6.0:
            tail_lock = smootherstep(6.0, 6.55, u)
            w_sp = [w * (1.0 - tail_lock) for w in w_sp[:6]] + [w_sp[6] * (1.0 - tail_lock) + tail_lock]

        # Smooth 90px exit from cranium rigid lock (472..562) -> zero gradient kink!
        head_lock = 1.0 - smootherstep(472.0, 562.0, fx)
        if head_lock > 0.0:
            w_sp = [w_sp[0] * (1.0 - head_lock) + head_lock] + [w * (1.0 - head_lock) for w in w_sp[1:]]

        # Radial fork-notch C1 blend centered at V-notch apex (1174, 226)
        div_x = 1176.0 + max(0.0, 226.0 - fy) * 0.06
        r_notch = math.hypot(fx - 1174.0, fy - 226.0)
        w_fu = 0.0
        w_fd = 0.0
        if fx < div_x:
            in_u = smootherstep(970.0, 1020.0, fx) * (1.0 - smootherstep(235.0, 285.0, fy))
            w_fu = in_u * smootherstep(22.0, 92.0, r_notch)
        else:
            in_d = smootherstep(1158.0, 1188.0, fx) * (1.0 - smootherstep(295.0, 345.0, fy))
            w_fd = in_d * smootherstep(22.0, 92.0, r_notch)

        w_fluke = clamp(w_fu + w_fd, 0.0, 1.0)
        all_w: list[tuple[int, float]] = [(spine_ids[k], w_sp[k] * (1.0 - w_fluke)) for k in range(7)]
        if w_fu > 0.0:
            all_w.append((id_fu, w_fu))
        if w_fd > 0.0:
            all_w.append((id_fd, w_fd))

        pairs = sorted(all_w, key=lambda kv: -kv[1])[:4]
        pairs = [(bi, w) for bi, w in pairs if w > 0.004]
        s = sum(w for _, w in pairs)
        out.append([(bi, w / s) for bi, w in pairs])
    return out


def compute_mouth_weights(
    verts_full_px: np.ndarray,
    id_head: int,
    id_jaw: int,
) -> list[list[tuple[int, float]]]:
    out: list[list[tuple[int, float]]] = []
    for ix, iy in verts_full_px:
        y_top = float(np.interp(ix, [75, 180, 290, 385, 485], [474, 448, 434, 440, 482]))
        y_bot = float(np.interp(ix, [75, 175, 290, 395, 485], [556, 566, 536, 496, 524]))
        v = clamp((iy - y_top) / max(y_bot - y_top, 26.0), 0.0, 1.0)
        w_jaw = smootherstep(0.08, 0.92, v)
        hinge_damp = smootherstep(435.0, 495.0, float(ix))
        w_jaw = w_jaw * (1.0 - 0.45 * hinge_damp) + 0.5 * (0.45 * hinge_damp)
        if w_jaw < 0.01:
            out.append([(id_head, 1.0)])
        elif w_jaw > 0.99:
            out.append([(id_jaw, 1.0)])
        else:
            out.append([(id_head, 1.0 - w_jaw), (id_jaw, w_jaw)])
    return out


def compute_fin_near_weights(
    verts_full_px: np.ndarray,
    id_root: int,
    id_mid: int,
    id_tip: int,
) -> list[list[tuple[int, float]]]:
    """3-bone silky manta/whale pectoral wing weights from shoulder (605, 482) to sweeping tip (972, 736)."""
    p0 = np.array([605.0, 482.0])
    p1 = np.array([972.0, 736.0])
    d = p1 - p0
    L2 = float(d[0] * d[0] + d[1] * d[1])
    b_ids = [id_root, id_mid, id_tip]
    out: list[list[tuple[int, float]]] = []
    for ix, iy in verts_full_px:
        s = clamp(((ix - p0[0]) * d[0] + (iy - p0[1]) * d[1]) / L2, 0.0, 1.0)
        u = s * 2.0
        raw = [math.exp(-0.5 * ((u - k) / 0.64) ** 2) for k in range(3)]
        # Lock very root shoulder smoothly so shoulder never separates from torso
        root_lock = 1.0 - smootherstep(0.04, 0.24, s)
        s_r = sum(raw)
        ws = [r / s_r for r in raw]
        if root_lock > 0.0:
            ws = [ws[0] * (1.0 - root_lock) + root_lock, ws[1] * (1.0 - root_lock), ws[2] * (1.0 - root_lock)]
        pairs = [(b_ids[k], ws[k]) for k in range(3) if ws[k] > 0.01]
        norm = sum(w for _, w in pairs)
        out.append([(bi, w / norm) for bi, w in pairs])
    return out


def compute_fin_far_weights(
    verts_full_px: np.ndarray,
    id_root: int,
    id_tip: int,
) -> list[list[tuple[int, float]]]:
    """2-bone flexing far pectoral fin weights from (528, 595) to (648, 728)."""
    p0 = np.array([528.0, 595.0])
    p1 = np.array([648.0, 728.0])
    d = p1 - p0
    L2 = float(d[0] * d[0] + d[1] * d[1])
    out: list[list[tuple[int, float]]] = []
    for ix, iy in verts_full_px:
        s = clamp(((ix - p0[0]) * d[0] + (iy - p0[1]) * d[1]) / L2, 0.0, 1.0)
        w_tip = smootherstep(0.28, 0.84, s)
        if w_tip < 0.01:
            out.append([(id_root, 1.0)])
        elif w_tip > 0.99:
            out.append([(id_tip, 1.0)])
        else:
            out.append([(id_root, 1.0 - w_tip), (id_tip, w_tip)])
    return out


def add_weighted_ribbon(
    sb: SpineBuilder,
    slot_name: str,
    region_name: str,
    parent_bone: str,
    im: Image.Image,
    start_spine: tuple[float, float],
    angle_deg: float,
    scale: float = 1.0,
    n_bones: int = 6,
    color: str | None = None,
) -> list[str]:
    """Mount a silky 6-bone weighted undulating Van Gogh paint slipstream ribbon."""
    w, h = im.size
    rad = math.radians(angle_deg)
    ca, sa = math.cos(rad), math.sin(rad)

    def local_to_spine(lx_px: np.ndarray, ly_px: np.ndarray) -> np.ndarray:
        dx = lx_px * scale
        dy = (h * 0.5 - ly_px) * scale
        return np.column_stack([
            start_spine[0] + dx * ca - dy * sa,
            start_spine[1] + dx * sa + dy * ca,
        ])

    bone_names: list[str] = []
    b_ids: list[int] = []
    prev = parent_bone
    seg_x = np.linspace(0.0, w * 0.84, n_bones)
    for k in range(n_bones):
        bn = f"{slot_name}_{k}"
        pt = local_to_spine(np.array([seg_x[k]]), np.array([h * 0.5]))[0]
        bid = sb.add_bone(bn, prev, float(pt[0]), float(pt[1]))
        bone_names.append(bn)
        b_ids.append(bid)
        prev = bn

    v_px, uvs, tris = build_grid_mesh(im, spacing=16)
    wpts = local_to_spine(v_px[:, 0], v_px[:, 1])
    weights: list[list[tuple[int, float]]] = []
    for vx, _ in v_px:
        u = clamp((vx / max(w, 1.0)) * (n_bones - 0.5), 0.0, float(n_bones - 1))
        raw = [math.exp(-0.5 * ((u - k) / 0.72) ** 2) for k in range(n_bones)]
        pairs = sorted(enumerate(raw), key=lambda kv: -kv[1])[:3]
        pairs = [(b_ids[k], wv) for k, wv in pairs if wv > 0.015]
        s = sum(wv for _, wv in pairs)
        weights.append([(bi, wv / s) for bi, wv in pairs])

    sb.add_slot_mesh(slot_name, region_name, bone_names[0], im, wpts, uvs, tris, weights, color=color)
    return bone_names


# ==============================================================================
# Bi-Directional Cetacean Hydrodynamic Kinematics & 15 AAA Animation Clips (V3)
# ==============================================================================
def set_whale_body_and_spine(
    bp: dict,
    bx: float,
    by: float,
    w_body: float,
    w_head: float,
    w_neck: float,
    w_chest: float,
    w_mid: float,
    w_lumbar: float,
    w_peduncle: float,
    w_stock: float,
    w_fluke_u: float,
    w_fluke_d: float,
    chest_sx: float = 1.0,
    chest_sy: float = 1.0,
) -> None:
    """Apply world angles onto the bi-directional thoracic center-of-buoyancy whale skeleton!
    Uses sequential per-joint safe clamping along forward & rear branches so every dramatic
    silhouette achieves full curvature with ZERO mesh kinks or triangle inversions!
    """
    bp["body_root"] = (w_body, bx, by, 1.0, 1.0)
    d_chest = clamp(w_chest - w_body, -20.0, 20.0)
    acc_chest = w_body + d_chest
    bp["spine_chest"] = (d_chest, 0.0, 0.0, chest_sx, chest_sy)

    # Forward neck -> head branch
    d_neck = clamp(w_neck - acc_chest, -20.0, 20.0)
    acc_neck = acc_chest + d_neck
    d_head = clamp(w_head - acc_neck, -20.0, 20.0)
    bp["spine_neck"] = (d_neck, 0.0, 0.0, 1.0, 1.0)
    bp["spine_head"] = (d_head, 0.0, 0.0, 1.0, 1.0)

    # Rear mid -> lumbar -> peduncle -> stock -> forked flukes propulsion chain
    d_mid = clamp(w_mid - acc_chest, -22.0, 22.0)
    acc_mid = acc_chest + d_mid
    d_lum = clamp(w_lumbar - acc_mid, -25.0, 25.0)
    acc_lum = acc_mid + d_lum
    d_ped = clamp(w_peduncle - acc_lum, -26.0, 26.0)
    acc_ped = acc_lum + d_ped
    d_stk = clamp(w_stock - acc_ped, -28.0, 28.0)
    acc_stk = acc_ped + d_stk
    d_fu = clamp(w_fluke_u - acc_stk, -34.0, 26.0)
    d_fd = clamp(w_fluke_d - acc_stk, -34.0, 34.0)
    bp["spine_mid"] = (d_mid, 0.0, 0.0, 1.0, 1.0)
    bp["spine_lumbar"] = (d_lum, 0.0, 0.0, 1.0, 1.0)
    bp["tail_peduncle"] = (d_ped, 0.0, 0.0, 1.0, 1.0)
    bp["tail_stock"] = (d_stk, 0.0, 0.0, 1.0, 1.0)
    bp["tail_fluke_u"] = (d_fu, 0.0, 0.0, 1.0, 1.0)
    bp["tail_fluke_d"] = (d_fd, 0.0, 0.0, 1.0, 1.0)


def set_jaw_anatomical(bp: dict, open_deg: float) -> None:
    """Drive lower mandible from crisp bite clench (-2.5°) up to roaring wide open (31.0°)."""
    ang = clamp(open_deg, -2.5, 31.0)
    frac = ang / 28.0
    bp["jaw_bone"] = (ang, 4.5 * frac, -3.5 * frac, 1.0, 1.0)


def set_pectoral_wings(
    bp: dict,
    near_root_deg: float,
    near_mid_bend: float,
    near_tip_bend: float,
    far_root_deg: float,
    far_tip_bend: float,
    near_dx: float = 0.0,
    near_dy: float = 0.0,
    near_sx: float = 1.0,
    near_sy: float = 1.0,
    far_sx: float = 1.0,
    far_sy: float = 1.0,
    near_sc: float | None = None,
) -> None:
    """Drive the 3-bone near pectoral wing and 2-bone far fin with 2.5D hydrodynamic cupping,
    foreshortening (`near_sx`/`near_sy`, `far_sx`/`far_sy`), and lush S-curve feathering!
    Note: Setup near wing rests at -35° (down-back, clear below golden belly). Keeping `near_root_deg`
    bounded to `[-82°, +34°]` ensures sweeping back-open wings stay boldly readable below the belly
    contour instead of folding flat across the golden ribs!
    """
    if near_sc is not None:
        near_sx = near_sc
        near_sy = near_sc
    nsx = clamp(near_sx, 0.88, 1.12)
    nsy = clamp(near_sy, 0.76, 1.14)
    fsx = clamp(far_sx, 0.88, 1.12)
    fsy = clamp(far_sy, 0.78, 1.14)
    bp["fin_near_root"] = (clamp(near_root_deg, -82.0, 34.0), near_dx, near_dy, nsx, nsy)
    bp["fin_near_mid"] = (clamp(near_mid_bend, -36.0, 36.0), 0.0, 0.0, 1.0, 1.0)
    bp["fin_near_tip"] = (clamp(near_tip_bend, -42.0, 42.0), 0.0, 0.0, 1.0, 1.0)
    bp["fin_far_root"] = (clamp(far_root_deg, -56.0, 42.0), 0.0, 0.0, fsx, fsy)
    bp["fin_far_tip"] = (clamp(far_tip_bend, -34.0, 34.0), 0.0, 0.0, 1.0, 1.0)


def apply_hydrofoil_wings(
    bp: dict,
    t: float,
    carrier: dict,
    near_fn,
    far_fn=None,
    near_dx: float = 0.0,
    near_dy: float = 0.0,
    mid_lag: float = 0.065,
    tip_lag: float = 0.135,
    mid_gain: float = 0.62,
    tip_gain: float = 0.80,
    sx_bias: float = 0.0,
    sy_bias: float = 0.0,
    far_lag: float = 0.055,
) -> None:
    """Compute fluid 3-bone S-feathering + 2.5D perspective wing-cupping from a smooth sweep curve `near_fn(tau)`.
    - Forward-down scoop (`r < 0`, e.g. -52°..-62°): edge-on perspective foreshortening (`near_sy -> 0.78..0.85`)
      + cupped oar curve (`mid` & `tip` curve softly backward).
    - Back-wide regal spread (`r > 0`, e.g. +18°..+28°): broadside bloom (`near_sy -> 1.06..1.12`, `near_sx -> 1.05`)
      + sweeping manta/gull-wing S-curve (`mid` arches gracefully down-outward clear of the golden belly, `tip`
      feathers smoothly into the slipstream) while the far pectoral wing spreads forward-down in 3D stereo depth!
    """
    r_now = near_fn(t)
    r_mid = near_fn(t - mid_lag)
    r_tip = near_fn(t - tip_lag)

    fr = carrier["fin_r"] + r_now
    # Fluid water drag lags behind root velocity; poise forms cupped oar on scoop & manta S-wing on open spread
    drag_m = (r_mid - r_now) * mid_gain
    drag_t = (r_tip - r_mid) * tip_gain
    poise_m = -0.52 * max(fr, 0.0) - 0.24 * min(fr, 0.0)
    poise_t = 0.30 * max(fr, 0.0) - 0.28 * min(fr, 0.0)
    fm = carrier["fin_m"] * 0.50 + drag_m + poise_m
    ft = carrier["fin_t"] * 0.50 + drag_t + poise_t

    # 2.5D perspective foreshortening: edge-on thin when scooping forward, broadside lush when flared open
    if fr >= 0.0:
        u_open = clamp(fr / 28.0, 0.0, 1.15)
        near_sy = 0.98 + 0.115 * u_open + sy_bias
        near_sx = 1.00 + 0.055 * u_open + sx_bias
    else:
        u_cup = clamp(fr / 58.0, -1.25, 0.0)
        near_sy = 0.98 + 0.165 * u_cup + sy_bias
        near_sx = 1.00 + 0.042 * u_cup + sx_bias

    if far_fn is None:
        # Stereoscopic 3/4 wing pair: when near wing opens wide-back (+), far wing opens forward-down (-) so BOTH show!
        far_now = -r_now * 0.68 if r_now > 0.0 else -r_now * 0.34
        r_fprev = near_fn(t - far_lag)
        far_prev = -r_fprev * 0.68 if r_fprev > 0.0 else -r_fprev * 0.34
    else:
        far_now = far_fn(t)
        far_prev = far_fn(t - far_lag)
    far_r = carrier["far_r"] + far_now
    far_t = carrier["far_t"] * 0.55 + (far_prev - far_now) * 0.65 - 0.22 * far_r
    u_far = clamp(-far_r / 38.0, -0.8, 1.15)
    far_sy = 0.97 + 0.105 * u_far + sy_bias * 0.7
    far_sx = 1.00 + 0.040 * u_far

    set_pectoral_wings(
        bp, fr, fm, ft, far_r, far_t,
        near_dx=near_dx, near_dy=near_dy,
        near_sx=near_sx, near_sy=near_sy,
        far_sx=far_sx, far_sy=far_sy,
    )


def eval_living_spine(
    t: float,
    carrier: dict,
    body_pitch: float,
    head_fn,
    rear_wave_fn,
    tail_arch_fn=None,
    fluke_flare: float = 0.0,
    drag_gain: float = 0.16,
) -> tuple[float, ...]:
    """Build a 12-principle living whale spine with:
      1) Active head-leading counter-pitch (`head_fn` leads chest by 0.055s -> neck by 0.025s -> chest),
      2) Weighty low-frequency travelling hydrodynamic wave cascading sequentially down the rear chain
         (`mid @ 0.065s -> lumbar @ 0.130s -> peduncle @ 0.195s -> stock @ 0.260s -> flukes @ 0.330s`),
      3) Optional macro silhouette tail-arch contour (`tail_arch_fn`) and velocity-driven forked fluke drag!
    ZERO high-frequency micro-jitter — 100% heavy ocean-giant overlapping momentum!
    """
    h_lead = head_fn(t + 0.055)
    n_lead = head_fn(t + 0.024)
    c_lead = head_fn(t)

    w_chest = body_pitch + carrier["w_chest"] + 0.16 * c_lead
    w_neck = body_pitch + carrier["w_neck"] + 0.56 * n_lead
    w_head = body_pitch + carrier["w_head"] + 1.00 * h_lead

    lags = (0.065, 0.130, 0.195, 0.260)
    gains = (0.34, 0.64, 0.92, 1.18)
    arch_gains = (0.28, 0.56, 0.80, 1.00)

    rear_vals = []
    for lag, g, ag in zip(lags, gains, arch_gains):
        wv = rear_wave_fn(t - lag) * g
        av = (tail_arch_fn(t - lag * 0.28) * ag) if tail_arch_fn is not None else 0.0
        rear_vals.append(wv + av)

    dt_fd = 0.015
    st_now = rear_vals[3]
    st_prev = rear_wave_fn(t - lags[3] - dt_fd) * gains[3] + (
        tail_arch_fn(t - lags[3] * 0.28 - dt_fd) * arch_gains[3] if tail_arch_fn is not None else 0.0
    )
    st_vel = clamp((st_now - st_prev) / dt_fd, -190.0, 190.0)
    fluke_wave = rear_wave_fn(t - 0.330) * 1.34 + (
        tail_arch_fn(t - 0.105) * 1.14 if tail_arch_fn is not None else 0.0
    )
    drag = -st_vel * drag_gain
    dyn_spread = clamp(abs(st_vel) * 0.036, 0.0, 7.5)
    spread = fluke_flare + dyn_spread

    w_mid = body_pitch + carrier["w_mid"] + rear_vals[0]
    w_lumbar = body_pitch + carrier["w_lumbar"] + rear_vals[1]
    w_peduncle = body_pitch + carrier["w_peduncle"] + rear_vals[2]
    w_stock = body_pitch + carrier["w_stock"] + rear_vals[3]
    w_fu = body_pitch + carrier["w_fu"] + fluke_wave + drag + spread
    w_fd = body_pitch + carrier["w_fd"] + fluke_wave + drag - spread
    return w_head, w_neck, w_chest, w_mid, w_lumbar, w_peduncle, w_stock, w_fu, w_fd


def set_silk_ribbon(
    bp: dict,
    prefix: str,
    dx: float,
    dy: float,
    base_rot: float,
    phase: float,
    amp: float,
    sx: float = 1.0,
    sy: float = 1.0,
    curl_bias: float = 0.0,
    n_bones: int = 6,
) -> None:
    """Drive a 6-bone Van Gogh paint ribbon with progressive root-to-tip liquid silk undulation."""
    gains = [0.36, 0.64, 0.90, 1.12, 1.32, 1.48]
    bp[f"{prefix}_0"] = (base_rot + amp * gains[0] * math.sin(phase), dx, dy, sx, sy)
    for k in range(1, n_bones):
        ang = curl_bias * (0.45 + 0.16 * k) + amp * gains[k] * math.sin(phase - k * 0.82)
        bp[f"{prefix}_{k}"] = (clamp(ang, -26.0, 26.0), 0.0, 0.0, 1.0, 1.0)


def set_aristo_slipstream(
    bp: dict,
    sc: dict,
    t: float,
    energy: float,
    gather: float = 0.0,
    lift: float = 0.0,
    alpha_boost: float = 0.0,
) -> None:
    """Choreograph all 3 Van Gogh silk ribbons & 3 celestial astrolabe charms so they ALWAYS flow
    aerodynamically along the whale's dorsal/ventral slipstream like horizontal floating silk streamers —
    NEVER curling vertical like antennae/hooks, NEVER slapping across the face, and NEVER clipping top!
    """
    sw = t * 5.2
    e = clamp(energy, 0.0, 1.25)
    g = clamp(gather, 0.0, 1.25)
    lf = clamp(lift, -1.0, 1.0)

    # Aerodynamic horizontal silk flow: small base_rot & gentle curl_bias so ribbons stay silky S-waves!
    set_silk_ribbon(
        bp, "ribbon_cobalt",
        16.0 * math.cos(sw * 0.55) + 36.0 * e - 18.0 * g,
        14.0 * math.sin(sw * 0.55 - 0.6) + 18.0 * e - 12.0 * g + 10.0 * lf,
        2.0 - 5.0 * g + 4.5 * e,
        sw + 0.3, 10.5 + 6.5 * e + 2.5 * g,
        sx=1.0 + 0.16 * e - 0.04 * g, sy=1.0 + 0.04 * e,
        curl_bias=-1.8 * g + 1.6 * e,
    )
    set_silk_ribbon(
        bp, "ribbon_gold",
        18.0 * math.sin(sw * 0.55) + 44.0 * e - 14.0 * g,
        12.0 * math.cos(sw * 0.55 - 0.4) - 8.0 * e - 10.0 * g + 8.0 * lf,
        -2.5 + 4.5 * g - 4.0 * e,
        sw + 1.8, 11.0 + 7.0 * e + 2.5 * g,
        sx=1.0 + 0.18 * e - 0.04 * g, sy=1.0 + 0.04 * e,
        curl_bias=1.8 * g - 1.4 * e,
    )
    set_silk_ribbon(
        bp, "ribbon_crimson",
        14.0 * math.sin(sw * 0.55 + 1.0) + 48.0 * e - 14.0 * g,
        12.0 * math.sin(sw * 0.55 - 1.5) + 12.0 * e - 12.0 * g - 8.0 * lf,
        1.5 - 4.0 * g + 3.5 * e,
        sw + 3.1, 10.0 + 6.5 * e + 2.5 * g,
        sx=1.0 + 0.14 * e, sy=1.0 + 0.04 * e,
        curl_bias=1.6 * e,
    )

    # Celestial astrolabe charms orbit smoothly around the whale silhouette without clipping top edge
    star_sc = 1.0 + 0.28 * e + 0.14 * g
    bp["doodle_star_a"] = (
        18.0 * math.sin(sw * 0.6) + 46.0 * e - 24.0 * g,
        24.0 * math.cos(sw * 0.6) - 42.0 * e + 28.0 * g,
        22.0 * math.sin(sw * 0.6) + 26.0 * e - 24.0 * g,
        star_sc, star_sc,
    )
    bp["doodle_star_b"] = (
        -20.0 * math.cos(sw * 0.6) - 52.0 * e + 22.0 * g,
        26.0 * math.sin(sw * 0.6 + 0.8) + 44.0 * e - 22.0 * g,
        20.0 * math.cos(sw * 0.6 + 0.8) - 28.0 * e + 16.0 * g,
        star_sc * 0.98, star_sc * 0.98,
    )
    bp["doodle_crescent"] = (
        22.0 * math.sin(sw * 0.6 - 0.7) + 38.0 * e - 18.0 * g,
        22.0 * math.sin(sw * 0.6 - 1.1) + 40.0 * e - 20.0 * g,
        22.0 * math.cos(sw * 0.6 - 1.1) + 32.0 * e - 14.0 * g,
        1.0 + 0.24 * e + 0.12 * g, 1.0 + 0.24 * e + 0.12 * g,
    )

    a_val = clamp(0.84 + 0.14 * max(e, g * 0.7) + alpha_boost, 0.70, 1.0)
    for rk in ["ribbon_cobalt", "ribbon_gold", "ribbon_crimson", "doodle_star_a", "doodle_star_b", "doodle_crescent"]:
        sc[rk] = (1.0, 1.0, 1.0, a_val)


def set_throat_glow(sc: dict, intensity: float) -> None:
    """Drive subtle starry-throat luminosity pulse cleanly in Spine [0..1] RGBA range."""
    u = clamp(intensity, 0.0, 1.0)
    r = 0.85 + 0.15 * u
    g = 0.83 + 0.17 * u
    b = 0.94 + 0.06 * u
    sc["mouth_interior"] = (r, g, b, 1.0)


def eval_swim_carrier(t: float, scale: float = 1.0) -> dict[str, float]:
    """Continuous periodic deep-sea cetacean swimming carrier (period = IDLE_DUR = 3.60s).
    Features cranial stabilization counter-pitch, richer travelling S-wave propulsion,
    delayed trailing forked flukes, and 2.5D hydrodynamic wing-cupping!
    Spine angles (`w_head..w_fd`) are relative to `w_body` so body pitch NEVER cancels out.
    """
    phi = math.tau * (t / IDLE_DUR)

    # Second harmonic gives organic cetacean propulsion asymmetry (stronger power-downstroke, buoyant glide)
    def wv(lag: float) -> float:
        p = phi - lag
        return math.sin(p) + 0.22 * math.sin(2.0 * p - 0.42)

    stock = 36.0 * wv(2.86)
    stock_vel = math.cos(phi - 2.86) + 0.44 * math.cos(2.0 * (phi - 2.86) - 0.42)
    fluke_drag = -8.6 * stock_vel
    fluke_spread = 5.4 * math.cos(phi - 3.35)

    w_body_raw = 4.8 * math.cos(phi)
    # 2.5D wing rowing curve: smooth forward-cupping (-24°) -> broadside open glide (+16°)
    fin_cycle = math.sin(phi - 0.50) + 0.16 * math.sin(2.0 * (phi - 0.50) - 0.30)
    fin_r_raw = -4.5 + 19.5 * fin_cycle
    fin_m_raw = -4.0 + 17.5 * math.sin(phi - 1.35) - 0.30 * max(fin_r_raw, 0.0)
    fin_t_raw = -2.0 + 23.0 * math.sin(phi - 2.20) + 0.18 * max(fin_r_raw, 0.0)
    far_cycle = math.sin(phi + 1.35)
    far_r_raw = -6.0 + 16.0 * far_cycle
    far_t_raw = -3.0 + 17.5 * math.sin(phi + 0.55)

    return {
        "bx": scale * (16.5 * math.sin(phi * 2.0) + 5.0 * math.cos(phi)),
        "by": scale * (10.0 + 34.0 * math.sin(phi) + 6.0 * math.cos(phi * 2.0 - 0.35)),
        "w_body": scale * w_body_raw,
        # Cranial stabilization counter-pitch: head floats serenely while body & tail undulate!
        "w_head": scale * (-2.6 * math.cos(phi) + 3.4 * wv(0.00)),
        "w_neck": scale * (-1.1 * math.cos(phi) + 5.5 * wv(0.45)),
        "w_chest": scale * (6.8 * wv(0.88)),
        "w_mid": scale * (14.5 * wv(1.38)),
        "w_lumbar": scale * (22.8 * wv(1.88)),
        "w_peduncle": scale * (30.2 * wv(2.38)),
        "w_stock": scale * stock,
        "w_fu": scale * (stock * 1.16 + fluke_drag + fluke_spread),
        "w_fd": scale * (stock * 1.16 + fluke_drag - fluke_spread),
        "breath": scale * math.sin(phi - 0.55),
        "fin_r": scale * fin_r_raw,
        "fin_m": scale * fin_m_raw,
        "fin_t": scale * fin_t_raw,
        "fin_sx": 1.0 + scale * (0.030 * fin_cycle),
        "fin_sy": 1.0 + scale * (-0.045 + 0.098 * fin_cycle),
        "far_r": scale * far_r_raw,
        "far_t": scale * far_t_raw,
        "far_sy": 1.0 + scale * (-0.035 + 0.082 * far_cycle),
        "jaw": 3.2 + scale * (3.4 * math.sin(phi - 0.55)),
        "phi": phi,
    }


def eval_idle(t: float) -> tuple[dict, dict]:
    """Hypnotic 3.60s velvety weightless deep-sea whale glide — exact 0.00px periodic closure."""
    c = eval_swim_carrier(t, 1.0)
    phi = c["phi"]
    bp: dict = {}
    sc: dict = {}

    chest_sx = 1.0 + 0.032 * c["breath"]
    chest_sy = 1.0 - 0.026 * c["breath"]
    wb = c["w_body"]
    set_whale_body_and_spine(
        bp,
        c["bx"], c["by"], wb,
        wb + c["w_head"], wb + c["w_neck"], wb + c["w_chest"],
        wb + c["w_mid"], wb + c["w_lumbar"], wb + c["w_peduncle"], wb + c["w_stock"],
        wb + c["w_fu"], wb + c["w_fd"],
        chest_sx=chest_sx, chest_sy=chest_sy,
    )
    set_pectoral_wings(
        bp,
        c["fin_r"], c["fin_m"], c["fin_t"],
        c["far_r"], c["far_t"],
        near_dx=5.0 * math.cos(phi), near_dy=6.5 * math.sin(phi),
        near_sx=c["fin_sx"], near_sy=c["fin_sy"],
        far_sx=1.0, far_sy=c["far_sy"],
    )
    set_jaw_anatomical(bp, c["jaw"])
    set_throat_glow(sc, 0.20 + 0.16 * (0.5 + 0.5 * math.sin(phi - 0.5)))

    # Uncanny ochre eye: quick-dart predatory saccade around 1.00s + dreamy asymmetric blink @ 2.35s
    blink = asym_blink(t, 2.26, 2.35, 2.62)
    saccade = asym_pulse(t, 0.86, 1.00, 1.46, rise_pow=3.2, fall_pow=1.8)
    dil = 1.0 + 0.065 * math.sin(phi + 0.6) + 0.05 * saccade
    gaze_x = 3.6 * math.sin(phi - 0.35) - 4.8 * saccade
    gaze_y = 2.4 * math.cos(phi - 0.2) + 2.2 * saccade
    eye_sy = max(0.09, dil * (1.0 - 0.90 * blink))
    bp["eye_bone"] = (2.4 * math.sin(phi) - 3.0 * saccade, gaze_x, gaze_y, dil, eye_sy)

    # Aristocratic floating 6-bone hydrodynamic slipstream paint ribbons
    set_silk_ribbon(bp, "ribbon_cobalt", 20.0 * math.cos(phi), 20.0 * math.sin(phi - 0.7), 2.5, phi - 0.4, 11.2)
    set_silk_ribbon(bp, "ribbon_gold", 22.0 * math.sin(phi), 18.0 * math.cos(phi - 0.5), -3.0, phi - 1.3, 12.0)
    set_silk_ribbon(bp, "ribbon_crimson", 18.0 * math.sin(phi + 1.0), 16.0 * math.sin(phi - 1.7), 2.0, phi - 2.1, 10.8)

    # Orbiting hand-painted chalk stars & crescent moon
    sa_sc = 0.92 + 0.14 * math.sin(phi * 2.0)
    sb_sc = 0.90 + 0.16 * math.sin(phi * 2.0 + 2.1)
    cr_sc = 0.94 + 0.12 * math.cos(phi)
    bp["doodle_star_a"] = (14.0 * math.sin(phi), 26.0 * math.cos(phi), 28.0 * math.sin(phi), sa_sc, sa_sc)
    bp["doodle_star_b"] = (-16.0 * math.cos(phi), 30.0 * math.sin(phi + 0.9), 24.0 * math.cos(phi + 0.9), sb_sc, sb_sc)
    bp["doodle_crescent"] = (18.0 * math.sin(phi - 0.7), 24.0 * math.sin(phi - 1.2), 26.0 * math.cos(phi - 1.2), cr_sc, cr_sc)

    sc["ribbon_cobalt"] = (1.0, 1.0, 1.0, 0.80 + 0.11 * math.sin(phi))
    sc["ribbon_gold"] = (1.0, 1.0, 1.0, 0.84 + 0.10 * math.cos(phi))
    sc["ribbon_crimson"] = (1.0, 1.0, 1.0, 0.74 + 0.12 * math.sin(phi + 1.4))
    sc["doodle_star_a"] = (1.0, 1.0, 1.0, 0.82 + 0.16 * math.sin(phi * 2.0))
    sc["doodle_star_b"] = (1.0, 1.0, 1.0, 0.76 + 0.20 * math.cos(phi * 2.0))
    sc["doodle_crescent"] = (1.0, 1.0, 1.0, 0.84 + 0.12 * math.sin(phi + 0.8))
    return bp, sc


def blend_poses(a: tuple[dict, dict], b: tuple[dict, dict], w: float) -> tuple[dict, dict]:
    w = clamp(w, 0.0, 1.0)
    bp_a, sc_a = a
    bp_b, sc_b = b
    bp: dict = {}
    for k in set(bp_a.keys()) | set(bp_b.keys()):
        va = bp_a.get(k, (0.0, 0.0, 0.0, 1.0, 1.0))
        vb = bp_b.get(k, (0.0, 0.0, 0.0, 1.0, 1.0))
        bp[k] = tuple(va[i] + (vb[i] - va[i]) * w for i in range(5))
    sc: dict = {}
    for k in set(sc_a.keys()) | set(sc_b.keys()):
        ca = sc_a.get(k, (1.0, 1.0, 1.0, 1.0))
        cb = sc_b.get(k, (1.0, 1.0, 1.0, 1.0))
        sc[k] = tuple(ca[i] + (cb[i] - ca[i]) * w for i in range(4))
    return bp, sc


def wrap_to_idle0(eval_core, duration: float, fade_in: float = 0.09, fade_out: float = 0.22):
    """Guarantee exact 0.00px boundary continuity to idle_loop(0) at t=0 and t=duration."""
    idle0 = eval_idle(0.0)

    def wrapped(t: float) -> tuple[dict, dict]:
        if t <= 1e-6 or t >= duration - 1e-6:
            return idle0
        core = eval_core(t)
        w = 1.0
        if fade_in > 0.0 and t < fade_in:
            w = min(w, smootherstep(0.0, fade_in, t))
        if fade_out > 0.0 and t > duration - fade_out:
            w = min(w, 1.0 - smootherstep(duration - fade_out, duration, t))
        return blend_poses(idle0, core, w)

    return wrapped


def eval_brush_sweep_core(t: float) -> tuple[dict, dict]:
    """1.45s (hit @ 0.56s): Sovereign 3-Act Whale-Song Baritone Sweep (ZERO body-ramming, ZERO jitter!).
      - Act 1 (0.00..0.44s): Deep bowing convex-arch inhale (`by -38px, bx +26px, w_body +12°, head +14°`),
        near wing scoops forward-down (`-56°, near_sy 0.81`) with lush 3-bone oar curve, ribcage swells full.
      - Act 2 (0.42..0.76s, hit @ 0.56s): Head leads smoothly upward-and-level (`by +52px, bx +64px, w_body -13°`),
        both wings open in sweeping 3D glider spread (`near +22°, near_sy 1.09; far -32°`), jaw sings open `30°`,
      - Act 3 (0.68..1.40s): Single weighty hydrodynamic S-wave cascades sequentially from chest -> forked flukes!
    """
    c = eval_swim_carrier(t, 0.18)
    bp, sc = eval_idle(t % IDLE_DUR)

    bow = asym_pulse(t, 0.00, 0.32, 0.49, rise_pow=1.55, fall_pow=2.35)
    blast = impact_pulse(t, 0.40, 0.56, 1.24, hold=0.095, rise_pow=2.9, fall_pow=1.65)
    rebound = damped_rebound(t, 0.67, 0.72, cycles=0.95, decay=3.0)

    bx = c["bx"] + 26.0 * bow + 64.0 * blast + 12.0 * rebound
    by = c["by"] - 38.0 * bow + 52.0 * blast + 10.0 * rebound
    w_body = c["w_body"] + 12.0 * bow - 13.0 * blast - 2.5 * rebound

    def head_arc(tau: float) -> float:
        b = asym_pulse(tau, 0.00, 0.32, 0.49, 1.55, 2.35)
        p = impact_pulse(tau, 0.40, 0.56, 1.24, 0.095, 2.9, 1.65)
        r = damped_rebound(tau, 0.67, 0.72, 0.95, 3.0)
        return 14.0 * b - 9.0 * p - 2.0 * r

    def rear_wave(tau: float) -> float:
        b = asym_pulse(tau, 0.00, 0.32, 0.49, 1.55, 2.35)
        p = impact_pulse(tau, 0.40, 0.56, 1.24, 0.095, 2.9, 1.65)
        r = damped_rebound(tau, 0.67, 0.72, 0.95, 3.0)
        return -24.0 * b + 32.0 * p - 14.0 * r

    def tail_arch(tau: float) -> float:
        return 16.0 * impact_pulse(tau, 0.42, 0.58, 1.24, 0.09, 2.6, 1.65)

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_arc, rear_wave_fn=rear_wave, tail_arch_fn=tail_arch,
        fluke_flare=15.0 * blast + 4.0 * bow, drag_gain=0.16,
    )
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=1.0 - 0.062 * bow + 0.066 * blast - 0.015 * rebound,
        chest_sy=1.0 + 0.084 * bow - 0.042 * blast + 0.015 * rebound,
    )

    def near_wing(tau: float) -> float:
        return (
            -56.0 * asym_pulse(tau, 0.00, 0.32, 0.48, 1.55, 2.30)
            + 22.0 * impact_pulse(tau, 0.40, 0.56, 1.22, 0.095, 2.8, 1.65)
            - 10.0 * damped_rebound(tau, 0.68, 0.70, 0.95, 2.9)
        )

    def far_wing(tau: float) -> float:
        return (
            18.0 * asym_pulse(tau, 0.00, 0.32, 0.48, 1.55, 2.30)
            - 32.0 * impact_pulse(tau, 0.40, 0.56, 1.22, 0.095, 2.8, 1.65)
        )

    apply_hydrofoil_wings(
        bp, t, c, near_wing, far_fn=far_wing,
        near_dx=4.0 * blast - 6.0 * bow, near_dy=-12.0 * bow - 4.0 * blast,
        mid_lag=0.065, tip_lag=0.135,
    )

    set_jaw_anatomical(bp, c["jaw"] + 14.5 * bow + 29.8 * blast)
    set_throat_glow(sc, 0.28 + 0.72 * max(bow * 0.65, blast))
    bp["eye_bone"] = (4.0 * bow - 4.5 * blast, -3.5 * blast, -2.5 * bow + 3.5 * blast,
                      1.0 + 0.20 * blast, 1.0 + 0.20 * blast)

    set_aristo_slipstream(bp, sc, t, energy=blast, gather=bow, lift=0.55 * blast - 0.35 * bow)
    return bp, sc


def eval_rewrite_surge_core(t: float) -> tuple[dict, dict]:
    """1.55s (cast @ 0.62s): Balanced Choir-Seraph Harmonic Chord (regally centered — ZERO top-edge clipping!).
      - Act 1 (0.00..0.46s): Graceful tucked gather (`by -44px, bx +24px`, head bowed `+12°`,
        wings cradled forward `-54°, near_sy 0.82`, tail arched cleanly below).
      - Act 2 (0.38..1.38s, cast @ 0.62s): Smooth unfurling into centered sovereign levitation
        (`by +64px, bx +46px, w_body -18°`), head leads regally skyward (`-13°`), sweeping 3D seraph wings
        (`near +20°, near_sy 1.09; far -36°`), roaring harmonic chord `27°`, and tall royal S-curve tail arch (`+36°`)!
    """
    c = eval_swim_carrier(t, 0.20)
    bp, sc = eval_idle(t % IDLE_DUR)

    dip = asym_pulse(t, 0.00, 0.28, 0.49, rise_pow=1.55, fall_pow=2.25)
    soar = impact_pulse(t, 0.28, 0.62, 1.42, hold=0.11, rise_pow=2.35, fall_pow=1.65)
    crest = impact_pulse(t, 0.40, 0.62, 1.14, hold=0.09, rise_pow=2.2, fall_pow=1.7)
    rebound = damped_rebound(t, 0.76, 0.72, cycles=0.90, decay=3.0)

    bx = c["bx"] + 24.0 * dip + 46.0 * soar + 10.0 * rebound
    by = c["by"] - 44.0 * dip + 64.0 * soar + 8.0 * rebound
    w_body = c["w_body"] + 11.0 * dip - 18.0 * soar - 2.0 * rebound

    def head_arc(tau: float) -> float:
        d = asym_pulse(tau, 0.00, 0.28, 0.49, 1.55, 2.25)
        s = impact_pulse(tau, 0.28, 0.62, 1.40, 0.11, 2.35, 1.65)
        return 12.0 * d - 13.0 * s

    def rear_wave(tau: float) -> float:
        d = asym_pulse(tau, 0.00, 0.28, 0.49, 1.55, 2.25)
        s = impact_pulse(tau, 0.28, 0.62, 1.40, 0.11, 2.35, 1.65)
        r = damped_rebound(tau, 0.76, 0.72, 0.90, 3.0)
        return -25.0 * d + 20.0 * s - 12.0 * r

    def tail_arch(tau: float) -> float:
        # Proud royal S-curve crescent tail counter-arch framing the choir levitation!
        return 34.0 * impact_pulse(tau, 0.30, 0.62, 1.38, 0.10, 2.2, 1.65)

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_arc, rear_wave_fn=rear_wave, tail_arch_fn=tail_arch,
        fluke_flare=15.0 * crest + 4.0 * dip, drag_gain=0.15,
    )
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=1.0 - 0.068 * dip + 0.064 * crest,
        chest_sy=1.0 + 0.078 * dip + 0.032 * crest,
    )

    def seraph_wing(tau: float) -> float:
        return (
            -54.0 * asym_pulse(tau, 0.00, 0.28, 0.48, 1.55, 2.20)
            + 20.0 * impact_pulse(tau, 0.28, 0.62, 1.38, 0.105, 2.3, 1.65)
            - 9.0 * damped_rebound(tau, 0.76, 0.70, 0.90, 3.0)
        )

    def far_seraph_wing(tau: float) -> float:
        return (
            18.0 * asym_pulse(tau, 0.00, 0.28, 0.48, 1.55, 2.20)
            - 36.0 * impact_pulse(tau, 0.28, 0.62, 1.38, 0.105, 2.3, 1.65)
        )

    apply_hydrofoil_wings(
        bp, t, c, seraph_wing, far_fn=far_seraph_wing,
        near_dx=4.0 * soar - 8.0 * dip, near_dy=-10.0 * dip - 4.0 * soar,
        mid_lag=0.068, tip_lag=0.140,
    )

    set_jaw_anatomical(bp, c["jaw"] + 8.0 * dip + 27.0 * soar + 2.0 * crest)
    set_throat_glow(sc, 0.24 + 0.76 * max(soar, crest))
    bp["eye_bone"] = (4.0 * dip - 7.5 * soar, -3.5 * soar, -2.5 * dip + 4.5 * soar,
                      1.0 + 0.22 * crest, 1.0 + 0.22 * crest)

    set_aristo_slipstream(bp, sc, t, energy=soar * 1.05, gather=dip, lift=0.65 * soar - 0.35 * dip, alpha_boost=0.05)
    return bp, sc


def eval_tail_slam_core(t: float) -> tuple[dict, dict]:
    """1.60s (hit @ 0.48s, hit @ 0.94s): Twin Hydrodynamic Fluke-Whip Harmonic Chords (ZERO ramming, ZERO jitter!).
      - Beat 1 (0.48s): Whale coils tail high (+36°) & scoops wings forward (-46°, near_sy 0.84) ->
        snaps a weighty hydrodynamic tail DOWNSTROKE (torso bows +8°, head counter-lifts -14°, tail whips down -36°)
        driving resonant chord #1 (`jaw 27°`)!
      - Beat 2 (0.94s): Deep counter-bow (-42px, w_body +12°, wings -56°, tail low) ->
        soars high (+72px, w_body -16°) whipping the broad crescent tail HIGH OVERHEAD (+54° + 19° fluke flare!)
        with full 3D seraph wings (`near +24°, far -34°`) in chord #2!
    """
    c = eval_swim_carrier(t, 0.18)
    bp, sc = eval_idle(t % IDLE_DUR)

    w1 = asym_pulse(t, 0.00, 0.25, 0.43, rise_pow=1.55, fall_pow=2.4)
    p1 = impact_pulse(t, 0.34, 0.48, 0.72, hold=0.065, rise_pow=3.0, fall_pow=1.8)
    w2 = asym_pulse(t, 0.54, 0.74, 0.89, rise_pow=1.60, fall_pow=2.45)
    p2 = impact_pulse(t, 0.79, 0.94, 1.42, hold=0.085, rise_pow=3.15, fall_pow=1.65)
    rec = damped_rebound(t, 1.06, 0.48, cycles=0.95, decay=3.0)

    wind = max(w1, w2)
    pulse = max(p1, p2)

    bx = c["bx"] + 22.0 * w1 + 48.0 * p1 + 32.0 * w2 + 70.0 * p2 + 12.0 * rec
    by = c["by"] + 28.0 * w1 - 18.0 * p1 - 42.0 * w2 + 72.0 * p2 + 10.0 * rec
    w_body = c["w_body"] - 9.0 * w1 + 8.0 * p1 + 12.5 * w2 - 16.0 * p2 - 2.5 * rec

    def head_arc(tau: float) -> float:
        a1 = asym_pulse(tau, 0.00, 0.25, 0.43, 1.55, 2.4)
        b1 = impact_pulse(tau, 0.34, 0.48, 0.72, 0.065, 3.0, 1.8)
        a2 = asym_pulse(tau, 0.54, 0.74, 0.89, 1.60, 2.45)
        b2 = impact_pulse(tau, 0.79, 0.94, 1.42, 0.085, 3.15, 1.65)
        return -7.0 * a1 - 14.0 * b1 + 13.0 * a2 - 10.0 * b2

    def tail_whip(tau: float) -> float:
        a1 = asym_pulse(tau, 0.00, 0.25, 0.43, 1.55, 2.4)
        b1 = impact_pulse(tau, 0.34, 0.48, 0.72, 0.065, 3.0, 1.8)
        a2 = asym_pulse(tau, 0.54, 0.74, 0.89, 1.60, 2.45)
        b2 = impact_pulse(tau, 0.79, 0.94, 1.42, 0.085, 3.15, 1.65)
        r = damped_rebound(tau, 1.06, 0.48, 0.95, 3.0)
        return 32.0 * a1 - 36.0 * b1 - 32.0 * a2 + 34.0 * b2 - 15.0 * r

    def tail_crescent(tau: float) -> float:
        # Dramatic soaring crescent arch on Beat 2 whip release!
        return -16.0 * impact_pulse(tau, 0.34, 0.48, 0.70, 0.06, 2.9, 1.8) + 40.0 * impact_pulse(tau, 0.79, 0.94, 1.40, 0.085, 3.0, 1.65)

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_arc, rear_wave_fn=tail_whip, tail_arch_fn=tail_crescent,
        fluke_flare=14.5 * p1 + 19.0 * p2 + 4.0 * wind, drag_gain=0.18,
    )
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=1.0 - 0.055 * (w1 + w2) + 0.055 * p1 + 0.068 * p2,
        chest_sy=1.0 + 0.072 * (w1 + w2) - 0.036 * p1 - 0.042 * p2,
    )

    def wing_duet(tau: float) -> float:
        return (
            -48.0 * asym_pulse(tau, 0.00, 0.25, 0.42, 1.55, 2.35)
            + 16.0 * impact_pulse(tau, 0.34, 0.48, 0.71, 0.065, 2.9, 1.8)
            - 58.0 * asym_pulse(tau, 0.54, 0.74, 0.88, 1.60, 2.40)
            + 25.0 * impact_pulse(tau, 0.79, 0.94, 1.40, 0.085, 3.1, 1.65)
            - 10.0 * damped_rebound(tau, 1.08, 0.46, 0.95, 3.0)
        )

    def far_wing_duet(tau: float) -> float:
        return (
            16.0 * asym_pulse(tau, 0.00, 0.25, 0.42, 1.55, 2.35)
            - 24.0 * impact_pulse(tau, 0.34, 0.48, 0.71, 0.065, 2.9, 1.8)
            + 18.0 * asym_pulse(tau, 0.54, 0.74, 0.88, 1.60, 2.40)
            - 36.0 * impact_pulse(tau, 0.79, 0.94, 1.40, 0.085, 3.1, 1.65)
        )

    apply_hydrofoil_wings(
        bp, t, c, wing_duet, far_fn=far_wing_duet,
        near_dx=4.0 * pulse - 6.0 * wind, near_dy=-10.0 * w2 - 4.0 * pulse,
        mid_lag=0.065, tip_lag=0.135,
    )

    set_jaw_anatomical(bp, c["jaw"] + 12.0 * w1 + 27.0 * p1 + 14.0 * w2 + 30.5 * p2)
    set_throat_glow(sc, 0.26 + 0.74 * max(wind * 0.60, pulse))
    bp["eye_bone"] = (4.0 * w2 - 4.5 * pulse, -3.5 * pulse, 3.5 * pulse - 2.0 * w2,
                      1.0 + 0.20 * pulse, 1.0 + 0.20 * pulse)

    set_aristo_slipstream(bp, sc, t, energy=pulse, gather=wind, lift=0.60 * p2 - 0.30 * w2)
    return bp, sc


def eval_starry_deluge_core(t: float) -> tuple[dict, dict]:
    """1.85s (cast @ 0.42s, hit @ 0.78s): 3-Phase Cinematic Vacuum Inhale -> Moving Hold -> Organ Sonic Cannon!
    ZERO body-ramming, ZERO high-frequency micro-jitter:
      - Phase 1 (0.00..0.44s, cast @ 0.42s): Deep coiled S-spiral vacuum inhale (`bx +68px, by +24px, w_body -11°`,
        head tucked +11° watching target, ribs compressed tight `sx 0.90, sy 1.11`, tail coiled HIGH-OVERHEAD `+54°`
        like a drawn spring, near wing swept forward-cupping `-62°, near_sy 0.79` cradling the blazing throat vacuum).
      - Phase 2 (0.44..0.72s): Breathless Moving-Hold Lock-On — snout levels dead-horizontal aimed straight at
        Ironclad (`w_body -> -2°, head -2°, by +44px`), wings cock back (`+16°`), tail pulls taut-level (`-18°`)!
      - Phase 3 (0.78..1.58s, hit @ 0.78s): Majestic Organ Sonic Cannon Recoil — dead-level horizontal lock
        (`w_body -4°, head +1°`), instantaneous chest expansion (`sx 1.09, sy 0.93`), jaw locks maximal `31.0°`,
        heavy sweeping backward acoustic thrust (`bx +96px, by +50px`), broad sweeping 3D organ wings
        (`near +26°, near_sy 1.11; far -38°`), and a weighty double-crest hydrodynamic wave cascading down the tail!
    """
    c = eval_swim_carrier(t, 0.16)
    bp, sc = eval_idle(t % IDLE_DUR)

    coil = impact_pulse(t, 0.00, 0.40, 0.68, hold=0.07, rise_pow=1.85, fall_pow=2.15)
    aim_hold = impact_pulse(t, 0.42, 0.58, 0.79, hold=0.11, rise_pow=1.85, fall_pow=2.6)
    cannon = impact_pulse(t, 0.68, 0.78, 1.62, hold=0.34, rise_pow=3.2, fall_pow=1.65)
    rebound = damped_rebound(t, 1.16, 0.64, cycles=0.90, decay=2.8)

    organ_swell = math.sin((t - 0.78) * 10.2) * cannon if t > 0.76 else 0.0

    # Non-ramming 3-phase trajectory: coiled S-spiral -> poised horizontal lock-on -> heavy backward thrust!
    bx = c["bx"] + 68.0 * coil + 54.0 * aim_hold * (1.0 - 0.55 * coil) + 96.0 * cannon + 14.0 * rebound
    by = c["by"] + 24.0 * coil + 44.0 * aim_hold * (1.0 - 0.45 * coil) + 50.0 * cannon + 10.0 * rebound
    w_body = c["w_body"] - 11.0 * coil - 2.0 * aim_hold - 4.5 * cannon - 2.5 * rebound

    def head_arc(tau: float) -> float:
        cl = impact_pulse(tau, 0.00, 0.40, 0.68, 0.07, 1.85, 2.15)
        ah = impact_pulse(tau, 0.42, 0.58, 0.79, 0.11, 1.85, 2.6)
        cn = impact_pulse(tau, 0.68, 0.78, 1.62, 0.34, 3.2, 1.65)
        # Inhale bows brow (+11°) creating taut S-neck; lock-on & cannon aim dead-horizontal straight at Ironclad!
        return 11.0 * cl - 1.5 * ah + 2.0 * cn

    def rear_wave(tau: float) -> float:
        cl = impact_pulse(tau, 0.00, 0.40, 0.68, 0.07, 1.85, 2.15)
        ah = impact_pulse(tau, 0.42, 0.58, 0.79, 0.11, 1.85, 2.6)
        cn = impact_pulse(tau, 0.68, 0.78, 1.62, 0.34, 3.2, 1.65)
        rb = damped_rebound(tau, 1.16, 0.64, 0.90, 2.8)
        wave2 = (24.0 * math.sin((tau - 0.74) * 10.5) * cn) if tau > 0.72 else 0.0
        return 26.0 * cl - 20.0 * ah + 14.0 * cn + wave2 - 14.0 * rb

    def coil_arch(tau: float) -> float:
        # Unmistakable coiled overhead spring during Phase 1 vacuum inhale, releasing smoothly into cannon wave!
        return 38.0 * impact_pulse(tau, 0.00, 0.40, 0.64, 0.07, 1.85, 2.2) - 10.0 * impact_pulse(tau, 0.44, 0.60, 0.76, 0.08, 2.0, 2.4)

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_arc, rear_wave_fn=rear_wave, tail_arch_fn=coil_arch,
        fluke_flare=18.5 * cannon + 7.0 * coil + 4.0 * aim_hold, drag_gain=0.17,
    )
    sx = 1.0 - 0.095 * coil - 0.025 * aim_hold + 0.090 * cannon + 0.014 * organ_swell
    sy = 1.0 + 0.105 * coil + 0.025 * aim_hold - 0.068 * cannon - 0.012 * organ_swell
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=sx, chest_sy=sy,
    )

    def wing_organ(tau: float) -> float:
        cl = impact_pulse(tau, 0.00, 0.40, 0.64, 0.06, 1.9, 2.3)
        ah = impact_pulse(tau, 0.44, 0.60, 0.76, 0.08, 2.0, 2.4)
        cn = impact_pulse(tau, 0.68, 0.78, 1.58, 0.34, 3.1, 1.65)
        rb = damped_rebound(tau, 1.18, 0.60, 0.90, 2.8)
        return -62.0 * cl + 16.0 * ah + 26.0 * cn - 12.0 * rb

    def far_wing_organ(tau: float) -> float:
        cl = impact_pulse(tau, 0.00, 0.40, 0.64, 0.06, 1.9, 2.3)
        ah = impact_pulse(tau, 0.44, 0.60, 0.76, 0.08, 2.0, 2.4)
        cn = impact_pulse(tau, 0.68, 0.78, 1.58, 0.34, 3.1, 1.65)
        return 20.0 * cl - 24.0 * ah - 38.0 * cn

    apply_hydrofoil_wings(
        bp, t, c, wing_organ, far_fn=far_wing_organ,
        near_dx=-8.0 * coil + 6.0 * cannon, near_dy=-10.0 * coil - 4.0 * cannon,
        mid_lag=0.068, tip_lag=0.142, mid_gain=0.64, tip_gain=0.82,
    )

    jaw_vac = 27.5 * impact_pulse(t, 0.04, 0.42, 0.74, hold=0.08, rise_pow=1.7, fall_pow=2.2)
    jaw_val = max(c["jaw"] + jaw_vac, c["jaw"] + 24.0 * aim_hold, 31.0 * cannon + c["jaw"] * (1.0 - cannon))
    set_jaw_anatomical(bp, jaw_val)
    set_throat_glow(sc, 0.28 + 0.72 * max(coil, aim_hold * 0.92, cannon))
    bp["eye_bone"] = (
        -6.0 * coil + 3.0 * cannon,
        -4.5 * max(aim_hold, cannon),
        4.0 * coil + 2.0 * cannon,
        1.0 + 0.26 * max(coil * 0.75, aim_hold * 0.85, cannon),
        1.0 + 0.26 * max(coil * 0.75, aim_hold * 0.85, cannon),
    )

    set_aristo_slipstream(
        bp, sc, t,
        energy=cannon * 1.15 + 0.35 * aim_hold,
        gather=coil * 1.15,
        lift=0.40 * cannon + 0.20 * coil,
        alpha_boost=0.06 * max(coil, cannon),
    )
    return bp, sc


def eval_impasto_tide_core(t: float) -> tuple[dict, dict]:
    """1.65s (hits @ 0.42s, 0.74s, 1.06s): 3-Note Rising Crescendo Whale-Song Arpeggio (ZERO ramming, ZERO jitter!).
      - Note 1 (0.42s): Low crouched bass note (`by -14px, w_body +2°`, wing mid-cupped `-10°`, jaw `22°`).
      - Note 2 (0.74s): Rising mid-air fifth (`by +36px, bx +56px, w_body -10°`, wing sweeping `+14°`, jaw `27°`).
      - Note 3 (1.06s): Towering soprano apex (`by +82px, bx +78px, w_body -18°, head -11°`, 3D seraph wings
        `near +26°, far -36°`, soaring tail crescent `+40°`, jaw `31°`).
    """
    c = eval_swim_carrier(t, 0.18)
    bp, sc = eval_idle(t % IDLE_DUR)

    w1 = asym_pulse(t, 0.00, 0.20, 0.37, 1.55, 2.3)
    h1 = impact_pulse(t, 0.28, 0.42, 0.62, hold=0.048, rise_pow=2.9, fall_pow=1.85)
    w2 = asym_pulse(t, 0.44, 0.56, 0.69, 1.60, 2.3)
    h2 = impact_pulse(t, 0.60, 0.74, 0.94, hold=0.055, rise_pow=3.0, fall_pow=1.80)
    w3 = asym_pulse(t, 0.76, 0.89, 1.01, 1.65, 2.4)
    h3 = impact_pulse(t, 0.92, 1.06, 1.48, hold=0.090, rise_pow=3.2, fall_pow=1.65)
    rec = damped_rebound(t, 1.16, 0.46, cycles=0.95, decay=3.0)

    gather_any = max(w1, w2, w3)
    hits_any = max(h1, h2, h3)

    # Clear 3-tier vertical staircase crescendo: low (-14px) -> mid (+36px) -> towering zenith (+82px)!
    bx = c["bx"] + 20.0 * w1 + 36.0 * h1 + 26.0 * w2 + 56.0 * h2 + 34.0 * w3 + 78.0 * h3 + 12.0 * rec
    by = c["by"] - 36.0 * w1 - 14.0 * h1 - 12.0 * w2 + 36.0 * h2 - 4.0 * w3 + 82.0 * h3 + 10.0 * rec
    w_body = c["w_body"] + 11.0 * w1 + 2.0 * h1 + 8.0 * w2 - 10.0 * h2 + 10.0 * w3 - 18.0 * h3 - 2.5 * rec

    def head_arc(tau: float) -> float:
        a1 = asym_pulse(tau, 0.00, 0.20, 0.37, 1.55, 2.3)
        b1 = impact_pulse(tau, 0.28, 0.42, 0.62, 0.048, 2.9, 1.85)
        a2 = asym_pulse(tau, 0.44, 0.56, 0.69, 1.60, 2.3)
        b2 = impact_pulse(tau, 0.60, 0.74, 0.94, 0.055, 3.0, 1.80)
        a3 = asym_pulse(tau, 0.76, 0.89, 1.01, 1.65, 2.4)
        b3 = impact_pulse(tau, 0.92, 1.06, 1.48, 0.090, 3.2, 1.65)
        return 12.0 * a1 - 4.5 * b1 + 9.0 * a2 - 8.0 * b2 + 11.0 * a3 - 11.5 * b3

    def rear_wave(tau: float) -> float:
        a1 = asym_pulse(tau, 0.00, 0.20, 0.37, 1.55, 2.3)
        b1 = impact_pulse(tau, 0.28, 0.42, 0.62, 0.048, 2.9, 1.85)
        a2 = asym_pulse(tau, 0.44, 0.56, 0.69, 1.60, 2.3)
        b2 = impact_pulse(tau, 0.60, 0.74, 0.94, 0.055, 3.0, 1.80)
        a3 = asym_pulse(tau, 0.76, 0.89, 1.01, 1.65, 2.4)
        b3 = impact_pulse(tau, 0.92, 1.06, 1.48, 0.090, 3.2, 1.65)
        r = damped_rebound(tau, 1.16, 0.46, 0.95, 3.0)
        return -20.0 * a1 - 12.0 * b1 - 18.0 * a2 + 20.0 * b2 - 24.0 * a3 + 30.0 * b3 - 14.0 * r

    def crescendo_arch(tau: float) -> float:
        return -12.0 * impact_pulse(tau, 0.28, 0.42, 0.62, 0.048, 2.8, 1.8) + 34.0 * impact_pulse(tau, 0.92, 1.06, 1.46, 0.090, 3.1, 1.65)

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_arc, rear_wave_fn=rear_wave, tail_arch_fn=crescendo_arch,
        fluke_flare=8.0 * h1 + 12.5 * h2 + 18.0 * h3, drag_gain=0.16,
    )
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=1.0 - 0.056 * (w1 + w2 + w3) + 0.048 * h1 + 0.060 * h2 + 0.072 * h3,
        chest_sy=1.0 + 0.072 * (w1 + w2 + w3) - 0.032 * h1 - 0.040 * h2 - 0.048 * h3,
    )

    def wing_arpeggio(tau: float) -> float:
        return (
            -46.0 * asym_pulse(tau, 0.00, 0.20, 0.37, 1.55, 2.25)
            - 10.0 * impact_pulse(tau, 0.28, 0.42, 0.62, 0.048, 2.9, 1.80)
            - 48.0 * asym_pulse(tau, 0.44, 0.56, 0.68, 1.60, 2.25)
            + 14.0 * impact_pulse(tau, 0.60, 0.74, 0.94, 0.055, 3.0, 1.80)
            - 56.0 * asym_pulse(tau, 0.76, 0.89, 1.00, 1.65, 2.35)
            + 26.0 * impact_pulse(tau, 0.92, 1.06, 1.46, 0.090, 3.2, 1.65)
            - 10.0 * damped_rebound(tau, 1.18, 0.44, 0.95, 3.0)
        )

    def far_wing_arpeggio(tau: float) -> float:
        return (
            14.0 * asym_pulse(tau, 0.00, 0.20, 0.37, 1.55, 2.25)
            - 12.0 * impact_pulse(tau, 0.28, 0.42, 0.62, 0.048, 2.9, 1.80)
            - 24.0 * impact_pulse(tau, 0.60, 0.74, 0.94, 0.055, 3.0, 1.80)
            - 36.0 * impact_pulse(tau, 0.92, 1.06, 1.46, 0.090, 3.2, 1.65)
        )

    apply_hydrofoil_wings(
        bp, t, c, wing_arpeggio, far_fn=far_wing_arpeggio,
        near_dx=4.0 * hits_any - 6.0 * gather_any, near_dy=-8.0 * gather_any - 4.0 * hits_any,
        mid_lag=0.060, tip_lag=0.125,
    )

    jaw_val = c["jaw"] + 11.0 * (w1 + w2 + w3) + 22.0 * h1 + 27.0 * h2 + 30.8 * h3
    set_jaw_anatomical(bp, jaw_val)
    set_throat_glow(sc, 0.26 + 0.74 * max(gather_any * 0.55, hits_any))
    bp["eye_bone"] = (3.5 * gather_any - 4.5 * h3, -4.0 * hits_any, 3.5 * hits_any - 2.0 * gather_any,
                      1.0 + 0.22 * hits_any, 1.0 + 0.22 * hits_any)

    set_aristo_slipstream(bp, sc, t, energy=0.65 * h1 + 0.85 * h2 + 1.10 * h3, gather=gather_any, lift=0.70 * h3 - 0.25 * w1)
    return bp, sc


def eval_manic_draft_core(t: float) -> tuple[dict, dict]:
    """1.50s (cast @ 0.60s): Regal Nautilus S-Curl Defensive Shell (+58, +44) — head tucked protectively (+16°),
    tail arched gracefully overhead framing the sanctuary, near wing cupped cleanly forward-inward (`-74°, near_sy 0.82`)
    as a living hydro-mantle shield, and all 3 silk ribbons & celestial charms waltzing smoothly in a protective orbit!
    """
    c = eval_swim_carrier(t, 0.20)
    bp, sc = eval_idle(t % IDLE_DUR)

    coil = impact_pulse(t, 0.00, 0.56, 1.44, hold=0.14, rise_pow=2.1, fall_pow=1.7)
    pulse = impact_pulse(t, 0.38, 0.60, 1.18, hold=0.08, rise_pow=2.4, fall_pow=1.7)
    orbit_ang = t * 7.4

    bx = c["bx"] + 58.0 * coil + 8.0 * math.sin(orbit_ang) * pulse
    by = c["by"] + 44.0 * coil + 8.0 * math.cos(orbit_ang) * pulse
    w_body = c["w_body"] + 4.0 * coil

    w_chest = w_body + c["w_chest"] + 2.0 * coil
    w_neck = w_body + c["w_neck"] + 9.0 * coil
    w_head = w_body + c["w_head"] + 16.5 * coil
    w_mid = w_body + c["w_mid"] + 15.0 * coil
    w_lumbar = w_body + c["w_lumbar"] + 31.0 * coil
    w_peduncle = w_body + c["w_peduncle"] + 48.0 * coil
    w_stock = w_body + c["w_stock"] + 64.0 * coil
    w_fu = w_body + c["w_fu"] * 0.5 + 80.0 * coil + 5.0 * math.sin(orbit_ang) * pulse
    w_fd = w_body + c["w_fd"] * 0.5 + 70.0 * coil - 5.0 * math.sin(orbit_ang) * pulse

    set_whale_body_and_spine(
        bp, bx, by, w_body,
        w_head, w_neck, w_chest, w_mid, w_lumbar, w_peduncle, w_stock, w_fu, w_fd,
        chest_sx=1.0 - 0.072 * coil + 0.030 * pulse,
        chest_sy=1.0 + 0.078 * coil + 0.024 * pulse,
    )

    def shield_wing(tau: float) -> float:
        return -74.0 * impact_pulse(tau, 0.00, 0.56, 1.44, 0.14, 2.0, 1.7)

    def far_shield_wing(tau: float) -> float:
        return 26.0 * impact_pulse(tau, 0.00, 0.56, 1.44, 0.14, 2.0, 1.7)

    apply_hydrofoil_wings(
        bp, t, c, shield_wing, far_fn=far_shield_wing,
        near_dx=-16.0 * coil, near_dy=12.0 * coil,
        mid_lag=0.065, tip_lag=0.135, sy_bias=0.02 * pulse,
    )
    set_jaw_anatomical(bp, c["jaw"] + 13.5 * pulse)
    set_throat_glow(sc, 0.25 + 0.75 * pulse)
    bp["eye_bone"] = (6.0 * math.sin(orbit_ang) * pulse, -2.5 * coil, 2.5 * coil,
                      1.0 + 0.22 * pulse, 1.0 + 0.22 * pulse)

    for rname, r_off, base_dx, base_dy, curl_s in [
        ("ribbon_cobalt", 0.0, 18.0, 32.0, -3.5),
        ("ribbon_gold", 2.094, 22.0, -24.0, 3.5),
        ("ribbon_crimson", 4.188, 32.0, 18.0, 3.0),
    ]:
        ang = orbit_ang + r_off
        rx = (base_dx + 38.0 * math.cos(ang)) * coil
        ry = (base_dy + 30.0 * math.sin(ang)) * coil
        rot = (8.0 * math.cos(ang) - 6.0 * math.sin(ang)) * coil
        set_silk_ribbon(bp, rname, rx, ry, rot, orbit_ang * 1.15 + r_off, 12.5 * coil + 8.0,
                        sx=0.98 + 0.14 * pulse, sy=1.0 + 0.06 * pulse, curl_bias=curl_s * coil)
        sc[rname] = (1.0, 1.0, 1.0, 0.86 + 0.14 * pulse)

    for sname, s_off, bdx, bdy in [
        ("doodle_star_a", 0.4, 28.0, 22.0),
        ("doodle_star_b", 2.5, -24.0, 18.0),
        ("doodle_crescent", 4.6, -16.0, 26.0),
    ]:
        ang = orbit_ang * 1.10 + s_off
        bp[sname] = (
            36.0 * math.sin(ang) * coil,
            (bdx + 52.0 * math.cos(ang)) * coil,
            (bdy + 42.0 * math.sin(ang)) * coil,
            1.0 + 0.34 * pulse, 1.0 + 0.34 * pulse,
        )
        sc[sname] = (1.0, 1.0, 1.0, 0.86 + 0.14 * pulse)
    return bp, sc


def eval_twin_cleave_core(t: float) -> tuple[dict, dict]:
    """1.60s (hits @ 0.48s & 0.94s): 2-Act Contrasting Whale-Song Sonic Duet (ZERO body-ramming, ZERO jitter!).
      - Beat 1 (0.00..0.64s, hit @ 0.48s — Deep Baritone Bow -> Grounded Horizontal Pulse):
          * 0.00..0.34s Deep Bowing Inhale: dips low (`by -36px, bx +30px`), bows head downward (`w_body +11°, head +14°`),
            dorsal spine arches high, tail curls low, near wing scoops forward-down (`-52°, near_sy 0.83`), chest swells
            (`sx 0.94, sy 1.09`), jaw parts smoothly (`14°`).
          * 0.48s Choir Pulse #1 Release: head levels cleanly straight at target (`w_body -5°, head -6°, by +14px, bx +48px`),
            wings sweep into expansive horizontal glide (`near +10°, near_sy 1.06; far -22°`), jaw glides open `28°`,
            heavy down-swept propulsion tail wave!
      - Beat 2 (0.58..1.42s, hit @ 0.94s — Deeper Scoop -> Towering Soprano Crescendo):
          * 0.58..0.82s Deeper Counter-Scoop: dips lower (`by -48px, w_body +14°`, wings scooping `-60°, near_sy 0.80`).
          * 0.94s Towering Soprano Zenith: soars proudly high (`by +86px, bx +72px, w_body -19°, head -12°`),
            sweeping 3D angelic wings (`near +26°, near_sy 1.11; far -38°`), jaw full `31°`, soaring crescent tail
            whip-cascade (`+42°`) & wide fluke flare (`+18°`)!
    """
    c = eval_swim_carrier(t, 0.18)
    bp, sc = eval_idle(t % IDLE_DUR)

    bow1 = asym_pulse(t, 0.00, 0.28, 0.44, rise_pow=1.55, fall_pow=2.35)
    p1 = impact_pulse(t, 0.34, 0.48, 0.70, hold=0.065, rise_pow=2.95, fall_pow=1.85)

    bow2 = asym_pulse(t, 0.56, 0.74, 0.89, rise_pow=1.65, fall_pow=2.45)
    p2 = impact_pulse(t, 0.79, 0.94, 1.42, hold=0.095, rise_pow=3.15, fall_pow=1.65)
    rec = damped_rebound(t, 1.06, 0.48, cycles=0.95, decay=3.0)

    bow_any = max(bow1, bow2)
    pulse = max(p1, p2)

    # Unmistakable 2-act contrast: Beat 1 grounded baritone (+14px, -5°) -> Beat 2 towering soprano (+86px, -19°)!
    bx = c["bx"] + 30.0 * bow1 + 48.0 * p1 + 38.0 * bow2 + 72.0 * p2 + 12.0 * rec
    by = c["by"] - 36.0 * bow1 + 14.0 * p1 - 48.0 * bow2 + 86.0 * p2 + 10.0 * rec
    w_body = c["w_body"] + 11.0 * bow1 - 5.0 * p1 + 14.0 * bow2 - 19.0 * p2 - 2.5 * rec

    def head_arc(tau: float) -> float:
        b1 = asym_pulse(tau, 0.00, 0.28, 0.44, 1.55, 2.35)
        r1 = impact_pulse(tau, 0.34, 0.48, 0.70, 0.065, 2.95, 1.85)
        b2 = asym_pulse(tau, 0.56, 0.74, 0.89, 1.65, 2.45)
        r2 = impact_pulse(tau, 0.79, 0.94, 1.42, 0.095, 3.15, 1.65)
        return 14.0 * b1 - 6.0 * r1 + 15.0 * b2 - 12.5 * r2

    def rear_wave(tau: float) -> float:
        b1 = asym_pulse(tau, 0.00, 0.28, 0.44, 1.55, 2.35)
        r1 = impact_pulse(tau, 0.34, 0.48, 0.70, 0.065, 2.95, 1.85)
        b2 = asym_pulse(tau, 0.56, 0.74, 0.89, 1.65, 2.45)
        r2 = impact_pulse(tau, 0.79, 0.94, 1.42, 0.095, 3.15, 1.65)
        rb = damped_rebound(tau, 1.06, 0.48, 0.95, 3.0)
        return -24.0 * b1 - 14.0 * r1 - 28.0 * b2 + 30.0 * r2 - 14.0 * rb

    def soprano_arch(tau: float) -> float:
        return -14.0 * impact_pulse(tau, 0.34, 0.48, 0.70, 0.065, 2.9, 1.85) + 38.0 * impact_pulse(tau, 0.79, 0.94, 1.40, 0.095, 3.1, 1.65)

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_arc, rear_wave_fn=rear_wave, tail_arch_fn=soprano_arch,
        fluke_flare=11.0 * p1 + 18.0 * p2 + 4.0 * bow_any, drag_gain=0.17,
    )
    sx = 1.0 - 0.060 * bow1 - 0.072 * bow2 + 0.056 * p1 + 0.074 * p2
    sy = 1.0 + 0.090 * bow1 + 0.102 * bow2 - 0.036 * p1 - 0.046 * p2
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=sx, chest_sy=sy,
    )

    def wing_duet(tau: float) -> float:
        return (
            -52.0 * asym_pulse(tau, 0.00, 0.28, 0.43, 1.55, 2.35)
            + 10.0 * impact_pulse(tau, 0.34, 0.48, 0.70, 0.065, 2.9, 1.80)
            - 60.0 * asym_pulse(tau, 0.56, 0.74, 0.88, 1.65, 2.40)
            + 26.0 * impact_pulse(tau, 0.79, 0.94, 1.40, 0.095, 3.1, 1.65)
            - 10.0 * damped_rebound(tau, 1.08, 0.46, 0.95, 3.0)
        )

    def far_wing_duet(tau: float) -> float:
        return (
            16.0 * asym_pulse(tau, 0.00, 0.28, 0.43, 1.55, 2.35)
            - 22.0 * impact_pulse(tau, 0.34, 0.48, 0.70, 0.065, 2.9, 1.80)
            + 20.0 * asym_pulse(tau, 0.56, 0.74, 0.88, 1.65, 2.40)
            - 38.0 * impact_pulse(tau, 0.79, 0.94, 1.40, 0.095, 3.1, 1.65)
        )

    apply_hydrofoil_wings(
        bp, t, c, wing_duet, far_fn=far_wing_duet,
        near_dx=4.0 * p1 + 6.0 * p2 - 8.0 * bow_any,
        near_dy=-10.0 * bow1 - 12.0 * bow2 - 3.0 * p1 - 4.0 * p2,
        mid_lag=0.065, tip_lag=0.135, mid_gain=0.62, tip_gain=0.80,
    )

    jaw_val = c["jaw"] + 11.0 * bow1 + 25.0 * p1 + 13.0 * bow2 + 28.0 * p2
    set_jaw_anatomical(bp, jaw_val)
    set_throat_glow(sc, 0.28 + 0.72 * max(bow_any * 0.65, pulse))
    bp["eye_bone"] = (4.5 * bow_any - 5.5 * p2, -4.0 * pulse, -2.5 * bow_any + 4.5 * pulse,
                      1.0 + 0.24 * pulse, 1.0 + 0.24 * pulse)

    set_aristo_slipstream(bp, sc, t, energy=0.80 * p1 + 1.15 * p2, gather=bow_any, lift=0.75 * p2 - 0.35 * bow_any)
    return bp, sc


def eval_hurt_core(t: float) -> tuple[dict, dict]:
    """0.55s: Weighty ocean-giant knockback recoil (+98, +38, nose whipped back -17°, jaw gasping 25°,
    eye dilated 1.32x, volume-preserving squash-recoil) + heavy damped hydro wave cascading to the flukes!
    """
    c = eval_swim_carrier(t, 0.18)
    bp, sc = eval_idle(t % IDLE_DUR)

    hit = impact_pulse(t, 0.00, 0.065, 0.48, hold=0.036, rise_pow=3.2, fall_pow=1.85)
    shudder = damped_rebound(t, 0.04, 0.45, cycles=1.45, decay=3.6)

    bx = c["bx"] + 98.0 * hit + 16.0 * shudder
    by = c["by"] + 38.0 * hit + 9.0 * shudder
    w_body = c["w_body"] - 17.0 * hit + 4.0 * shudder

    def head_recoil(tau: float) -> float:
        h = impact_pulse(tau, 0.00, 0.065, 0.46, 0.036, 3.2, 1.85)
        s = damped_rebound(tau, 0.04, 0.44, 1.45, 3.6)
        return -12.0 * h + 7.5 * s

    def rear_recoil(tau: float) -> float:
        h = impact_pulse(tau, 0.00, 0.065, 0.46, 0.036, 3.2, 1.85)
        s = damped_rebound(tau, 0.04, 0.44, 1.45, 3.6)
        return 26.0 * h - 14.0 * s

    sp = eval_living_spine(
        t, c, w_body,
        head_fn=head_recoil, rear_wave_fn=rear_recoil,
        fluke_flare=11.0 * hit, drag_gain=0.16,
    )
    set_whale_body_and_spine(
        bp, bx, by, w_body, *sp,
        chest_sx=1.0 - 0.098 * hit + 0.024 * shudder,
        chest_sy=1.0 + 0.102 * hit - 0.024 * shudder,
    )

    def wing_recoil(tau: float) -> float:
        return (
            26.0 * impact_pulse(tau, 0.00, 0.065, 0.46, 0.036, 3.0, 1.80)
            - 12.0 * damped_rebound(tau, 0.04, 0.44, 1.45, 3.6)
        )

    def far_wing_recoil(tau: float) -> float:
        return -34.0 * impact_pulse(tau, 0.00, 0.065, 0.46, 0.036, 3.0, 1.80)

    apply_hydrofoil_wings(
        bp, t, c, wing_recoil, far_fn=far_wing_recoil,
        near_dx=12.0 * hit, near_dy=-2.0 * hit,
        mid_lag=0.045, tip_lag=0.095, mid_gain=0.60, tip_gain=0.78,
    )
    set_jaw_anatomical(bp, c["jaw"] + 23.0 * hit + 3.5 * shudder)
    set_throat_glow(sc, 0.25 + 0.75 * hit)
    bp["eye_bone"] = (-8.0 * hit, 4.0 * shudder, 5.0 * hit, 1.0 + 0.32 * hit, 1.0 + 0.32 * hit)

    set_silk_ribbon(bp, "ribbon_cobalt", 64.0 * hit, 28.0 * hit, 8.0 * hit, t * 9.5, 13.0 * hit + 8.5, curl_bias=2.0 * hit)
    set_silk_ribbon(bp, "ribbon_gold", 58.0 * hit, -22.0 * hit, -8.0 * hit, t * 10.0, 13.0 * hit + 8.5, curl_bias=-2.0 * hit)
    set_silk_ribbon(bp, "ribbon_crimson", 70.0 * hit, 16.0 * hit, 7.0 * hit, t * 9.0, 12.5 * hit + 8.0, curl_bias=1.8 * hit)
    bp["doodle_star_a"] = (42.0 * hit, 64.0 * hit, 44.0 * hit, 1.0 + 0.26 * hit, 1.0 + 0.26 * hit)
    bp["doodle_star_b"] = (-48.0 * hit, 72.0 * hit, -36.0 * hit, 1.0 + 0.26 * hit, 1.0 + 0.26 * hit)
    bp["doodle_crescent"] = (32.0 * hit, 58.0 * hit, 36.0 * hit, 1.0 + 0.24 * hit, 1.0 + 0.24 * hit)
    return bp, sc


def eval_die(t: float) -> tuple[dict, dict]:
    """1.60s: Sharp upward death gasp (0.16s) -> slow majestic nose-down capsize descent
    (by -205, pitch +25°, limp trailing tail & drooping wings) as ribbons detach skyward & dissolve!
    """
    c = eval_swim_carrier(0.0, 1.0)
    bp, sc = eval_idle(0.0)
    gasp = impact_pulse(t, 0.00, 0.16, 0.44, hold=0.030, rise_pow=2.8, fall_pow=1.8)
    u = smootherstep(0.14, 1.56, t)

    bx = c["bx"] + 46.0 * gasp + 38.0 * u
    by = c["by"] + 44.0 * gasp - 205.0 * u
    w_body = c["w_body"] - 14.0 * gasp + 25.0 * u

    # Head tilts steeply nose-down (+36° world) while rear tail trails limp & arched UP behind the sinking torso!
    w_head = w_body + c["w_head"] - 8.0 * gasp + 12.0 * u
    w_neck = w_body + c["w_neck"] - 5.0 * gasp + 7.0 * u
    w_chest = w_body + c["w_chest"] - 2.0 * gasp + 2.0 * u
    w_mid = w_body + c["w_mid"] + 7.0 * gasp - 10.0 * u
    w_lumbar = w_body + c["w_lumbar"] + 14.0 * gasp - 22.0 * u
    w_peduncle = w_body + c["w_peduncle"] + 20.0 * gasp - 34.0 * u
    w_stock = w_body + c["w_stock"] + 26.0 * gasp - 44.0 * u
    w_fu = w_body + c["w_fu"] + 32.0 * gasp - 54.0 * u
    w_fd = w_body + c["w_fd"] + 28.0 * gasp - 42.0 * u
    set_whale_body_and_spine(
        bp, bx, by, w_body,
        w_head, w_neck, w_chest, w_mid, w_lumbar, w_peduncle, w_stock, w_fu, w_fd,
        chest_sx=1.0 - 0.045 * gasp + 0.03 * u,
        chest_sy=1.0 + 0.048 * gasp - 0.03 * u,
    )

    set_pectoral_wings(
        bp,
        c["fin_r"] + 32.0 * gasp - 46.0 * u,
        c["fin_m"] - 14.0 * gasp + 18.0 * u,
        c["fin_t"] - 18.0 * gasp + 22.0 * u,
        c["far_r"] + 20.0 * gasp - 32.0 * u,
        c["far_t"] - 10.0 * gasp + 16.0 * u,
        near_dy=8.0 * gasp - 16.0 * u,
        near_sx=c["fin_sx"] * (1.0 - 0.04 * u),
        near_sy=c["fin_sy"] * (1.0 + 0.06 * gasp - 0.14 * u),
        far_sy=c["far_sy"] * (1.0 - 0.10 * u),
    )
    set_jaw_anatomical(bp, c["jaw"] + 25.0 * gasp + 22.0 * u)
    eye_close = max(0.08, 1.0 - 0.92 * smootherstep(0.22, 0.92, t))
    bp["eye_bone"] = (-5.0 * gasp, 0.0, 4.0 * gasp, 1.0 + 0.22 * gasp, eye_close * (1.0 + 0.22 * gasp))

    disp = smootherstep(0.10, 1.45, t)
    set_silk_ribbon(bp, "ribbon_cobalt", 95.0 * disp, 145.0 * disp, 18.0 * disp, t * 3.2, 12.0, sx=1.0 + 0.24 * disp, sy=1.0 - 0.18 * disp)
    set_silk_ribbon(bp, "ribbon_gold", -85.0 * disp, 155.0 * disp, -18.0 * disp, t * 3.0 + 1.0, 12.0, sx=1.0 + 0.24 * disp, sy=1.0 - 0.18 * disp)
    set_silk_ribbon(bp, "ribbon_crimson", 85.0 * disp, 120.0 * disp, 14.0 * disp, t * 2.7 + 2.0, 11.0, sx=1.0 + 0.22 * disp, sy=1.0 - 0.18 * disp)
    bp["doodle_star_a"] = (65.0 * disp, -65.0 * disp, 155.0 * disp, 1.0 - 0.45 * disp, 1.0 - 0.45 * disp)
    bp["doodle_star_b"] = (-75.0 * disp, 78.0 * disp, 140.0 * disp, 1.0 - 0.45 * disp, 1.0 - 0.45 * disp)
    bp["doodle_crescent"] = (48.0 * disp, 35.0 * disp, 165.0 * disp, 1.0 - 0.40 * disp, 1.0 - 0.40 * disp)

    rib_a = 1.0 - smootherstep(0.24, 1.12, t)
    star_a = 1.0 - smootherstep(0.32, 1.24, t)
    body_a = 1.0 - smootherstep(0.55, 1.52, t)
    dim = 1.0 - 0.34 * u
    for sname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        sc[sname] = (dim, dim * 0.96, dim * 1.05, body_a)
    for rname in ["ribbon_cobalt", "ribbon_gold", "ribbon_crimson"]:
        sc[rname] = (1.0, 1.0, 1.0, 0.86 * rib_a)
    for stname in ["doodle_star_a", "doodle_star_b", "doodle_crescent"]:
        sc[stname] = (1.0, 1.0, 1.0, 0.86 * star_a)
    return bp, sc


def eval_summon(t: float) -> tuple[dict, dict]:
    """1.10s: Glides powerfully in from the right with authentic traveling cetacean tail kick & 2.5D pectoral brake!"""
    DUR = 1.10
    idle0 = eval_idle(0.0)
    if t >= DUR - 1e-6:
        return idle0
    c = eval_swim_carrier(0.0, 1.0)
    bp, sc = eval_idle(0.0)
    rem = 1.0 - smootherstep(0.0, DUR, t)
    fade = smootherstep(0.0, 0.28, t)
    brake = asym_pulse(t, 0.45, 0.76, DUR, rise_pow=2.0, fall_pow=1.7)
    phi = t * 7.8

    bx = c["bx"] + 340.0 * rem
    by = c["by"] + 62.0 * rem + 24.0 * math.sin(t * 5.2) * rem
    w_body = c["w_body"] - 8.5 * rem - 4.5 * brake
    set_whale_body_and_spine(
        bp, bx, by, w_body,
        w_body + c["w_head"] + (-7.0 + 5.0 * math.sin(phi)) * rem,
        w_body + c["w_neck"] + (-4.0 + 7.5 * math.sin(phi - 0.45)) * rem,
        w_body + c["w_chest"] + (-1.0 + 9.5 * math.sin(phi - 0.90)) * rem,
        w_body + c["w_mid"] + (6.0 + 15.0 * math.sin(phi - 1.45)) * rem,
        w_body + c["w_lumbar"] + (13.0 + 21.0 * math.sin(phi - 2.00)) * rem,
        w_body + c["w_peduncle"] + (20.0 + 26.0 * math.sin(phi - 2.55)) * rem,
        w_body + c["w_stock"] + (26.0 + 31.0 * math.sin(phi - 3.05)) * rem,
        w_body + c["w_fu"] + (34.0 + 36.0 * math.sin(phi - 3.55)) * rem,
        w_body + c["w_fd"] + (28.0 + 32.0 * math.sin(phi - 3.55)) * rem,
    )
    set_pectoral_wings(
        bp,
        c["fin_r"] + 28.0 * rem - 36.0 * brake,
        c["fin_m"] - 14.0 * rem + 20.0 * brake,
        c["fin_t"] - 18.0 * rem + 24.0 * brake,
        c["far_r"] - 18.0 * rem + 20.0 * brake,
        c["far_t"] + 12.0 * rem - 14.0 * brake,
        near_sx=c["fin_sx"] * (1.0 + 0.03 * rem - 0.03 * brake),
        near_sy=c["fin_sy"] * (1.0 + 0.06 * rem - 0.14 * brake),
        far_sy=c["far_sy"] * (1.0 - 0.08 * brake),
    )
    set_jaw_anatomical(bp, c["jaw"] + 12.0 * rem + 8.0 * brake)

    set_silk_ribbon(bp, "ribbon_cobalt", 115.0 * rem, 36.0 * rem, 14.0 * rem, phi, 14.0 * rem + 10.0, sx=0.78 + 0.22 * fade)
    set_silk_ribbon(bp, "ribbon_gold", 130.0 * rem, -28.0 * rem, -14.0 * rem, phi + 1.4, 14.0 * rem + 10.0, sx=0.78 + 0.22 * fade)
    set_silk_ribbon(bp, "ribbon_crimson", 105.0 * rem, 22.0 * rem, 10.0 * rem, phi + 2.8, 13.0 * rem + 9.0, sx=0.78 + 0.22 * fade)

    for sname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        col = sc.get(sname, (1.0, 1.0, 1.0, 1.0))
        sc[sname] = (col[0], col[1], col[2], col[3] * fade)
    for rname in ["ribbon_cobalt", "ribbon_gold", "ribbon_crimson", "doodle_star_a", "doodle_star_b", "doodle_crescent"]:
        base_a = sc.get(rname, (1.0, 1.0, 1.0, 0.84))[3]
        sc[rname] = (1.0, 1.0, 1.0, base_a * fade)
    return bp, sc


def eval_revive(t: float) -> tuple[dict, dict]:
    """1.10s: Surges upward out of starry paint swirl into a proud roaring breach crest & 2.5D seraph wing flare!"""
    DUR = 1.10
    idle0 = eval_idle(0.0)
    if t >= DUR - 1e-6:
        return idle0
    c = eval_swim_carrier(0.0, 1.0)
    bp, sc = eval_idle(0.0)
    rem = 1.0 - smootherstep(0.0, DUR, t)
    fade = smootherstep(0.0, 0.38, t)
    burst = impact_pulse(t, 0.16, 0.56, 1.06, hold=0.05, rise_pow=2.1, fall_pow=1.7)

    bx = c["bx"] + 28.0 * burst
    by = c["by"] - 132.0 * rem + 48.0 * burst
    w_body = c["w_body"] + 10.0 * rem - 14.0 * burst
    set_whale_body_and_spine(
        bp, bx, by, w_body,
        w_body + c["w_head"] + 12.0 * rem - 13.0 * burst,
        w_body + c["w_neck"] + 7.0 * rem - 8.0 * burst,
        w_body + c["w_chest"] + 2.0 * rem - 3.0 * burst,
        w_body + c["w_mid"] - 7.0 * rem + 7.0 * burst,
        w_body + c["w_lumbar"] - 16.0 * rem + 16.0 * burst,
        w_body + c["w_peduncle"] - 23.0 * rem + 24.0 * burst,
        w_body + c["w_stock"] - 30.0 * rem + 31.0 * burst,
        w_body + c["w_fu"] - 36.0 * rem + 38.0 * burst,
        w_body + c["w_fd"] - 30.0 * rem + 32.0 * burst,
        chest_sx=1.0 + 0.048 * burst, chest_sy=1.0 + 0.025 * burst,
    )
    set_pectoral_wings(
        bp,
        c["fin_r"] - 42.0 * rem + 40.0 * burst,
        c["fin_m"] + 18.0 * rem - 16.0 * burst,
        c["fin_t"] + 22.0 * rem - 20.0 * burst,
        c["far_r"] + 34.0 * burst, c["far_t"] - 12.0 * burst,
        near_sx=c["fin_sx"] * (1.0 + 0.04 * burst),
        near_sy=c["fin_sy"] * (1.0 - 0.14 * rem + 0.10 * burst),
        far_sy=c["far_sy"] * (1.0 + 0.08 * burst),
    )
    set_jaw_anatomical(bp, c["jaw"] + 24.0 * burst)
    set_throat_glow(sc, 0.25 + 0.75 * burst)
    eye_open = max(0.10, smootherstep(0.10, 0.58, t))
    bp["eye_bone"] = (-6.0 * burst, 0.0, 4.0 * burst, 1.0 + 0.18 * burst, eye_open * (1.0 + 0.18 * burst))

    sw = t * 7.5
    set_silk_ribbon(bp, "ribbon_cobalt", 48.0 * burst, 58.0 * burst, -14.0 * burst, sw, 14.0, sx=0.76 + 0.24 * fade + 0.18 * burst)
    set_silk_ribbon(bp, "ribbon_gold", 56.0 * burst, -36.0 * burst, 14.0 * burst, sw + 1.5, 15.0, sx=0.76 + 0.24 * fade + 0.20 * burst)
    set_silk_ribbon(bp, "ribbon_crimson", 42.0 * burst, 42.0 * burst, -12.0 * burst, sw + 3.0, 13.0, sx=0.76 + 0.24 * fade + 0.16 * burst)

    for sname in ["fin_far", "mouth_interior", "torso_mesh", "eye_iris", "jaw_lower", "fin_near"]:
        col = sc.get(sname, (1.0, 1.0, 1.0, 1.0))
        sc[sname] = (col[0], col[1], col[2], col[3] * fade)
    for rname in ["ribbon_cobalt", "ribbon_gold", "ribbon_crimson", "doodle_star_a", "doodle_star_b", "doodle_crescent"]:
        base_a = sc.get(rname, (1.0, 1.0, 1.0, 0.84))[3]
        sc[rname] = (1.0, 1.0, 1.0, base_a * fade)
    return bp, sc


# ==============================================================================
# Build Rig
# ==============================================================================
def build_rig() -> tuple[dict, dict[str, Image.Image], dict[str, float]]:
    extract_parts.extract_all()
    meta = json.loads((WORK / "parts_meta.json").read_text(encoding="utf-8"))
    parts_meta = meta["parts"]

    atlas_images: dict[str, Image.Image] = {}
    for pname in parts_meta:
        atlas_images[pname] = Image.open(PARTS_DIR / f"{pname}.png").convert("RGBA")

    sb = SpineBuilder("imagination_beast")

    # 1) Bi-Directional Center-of-Buoyancy Cetacean Skeleton (`spine_chest` = buoyancy pivot!)
    sb.add_bone("root", None, 0.0, 0.0)
    sb.add_bone("body_root", "root", *px_to_spine_pt(635.0, 368.0))
    sb.add_bone("spine_chest", "body_root", *px_to_spine_pt(635.0, 368.0))

    # Forward branch: chest -> neck -> head -> jaw & eye
    sb.add_bone("spine_neck", "spine_chest", *px_to_spine_pt(495.0, 378.0))
    sb.add_bone("spine_head", "spine_neck", *px_to_spine_pt(355.0, 402.0))
    sb.add_bone("jaw_bone", "spine_head", *px_to_spine_pt(485.0, 514.0))
    sb.add_bone("eye_bone", "spine_head", *px_to_spine_pt(447.0, 396.0))

    # Pectoral wing branches mounted cleanly on thoracic chest
    sb.add_bone("fin_near_root", "spine_chest", *px_to_spine_pt(605.0, 482.0))
    sb.add_bone("fin_near_mid", "fin_near_root", *px_to_spine_pt(728.0, 578.0))
    sb.add_bone("fin_near_tip", "fin_near_mid", *px_to_spine_pt(858.0, 668.0))
    sb.add_bone("fin_far_root", "spine_chest", *px_to_spine_pt(528.0, 595.0))
    sb.add_bone("fin_far_tip", "fin_far_root", *px_to_spine_pt(592.0, 668.0))

    # Backward hydrodynamic propulsion chain: chest -> mid -> lumbar -> peduncle -> stock -> forked flukes
    sb.add_bone("spine_mid", "spine_chest", *px_to_spine_pt(785.0, 352.0))
    sb.add_bone("spine_lumbar", "spine_mid", *px_to_spine_pt(935.0, 400.0))
    sb.add_bone("tail_peduncle", "spine_lumbar", *px_to_spine_pt(1062.0, 386.0))
    sb.add_bone("tail_stock", "tail_peduncle", *px_to_spine_pt(1146.0, 316.0))
    sb.add_bone("tail_fluke_u", "tail_stock", *px_to_spine_pt(1156.0, 254.0))
    sb.add_bone("tail_fluke_d", "tail_stock", *px_to_spine_pt(1188.0, 268.0))

    # 2) Slots in exact back-to-front draw order (14 slots = 12 meshes + ARROW_HIT_BACK/FRONT)!
    # 2a. Native targeting arrow back socket (slot index 0, before ribbon_crimson)
    sb.add_empty_slot("ARROW_HIT_BACK", "ARROW_HIT")

    # 2b. Background silky 6-bone slipstream ribbons
    add_weighted_ribbon(
        sb, "ribbon_crimson", "ribbon_crimson", "body_root",
        atlas_images["ribbon_crimson"],
        start_spine=px_to_spine_pt(845.0, 482.0), angle_deg=-6.0, scale=0.98, n_bones=6, color="ffffffc4",
    )
    add_weighted_ribbon(
        sb, "ribbon_cobalt", "ribbon_cobalt", "body_root",
        atlas_images["ribbon_cobalt"],
        start_spine=px_to_spine_pt(685.0, 212.0), angle_deg=5.0, scale=1.04, n_bones=6, color="ffffffd4",
    )

    def add_cutout_mesh(
        slot_name: str,
        default_bone: str,
        weight_fn,
        spacing: int = 18,
        use_quad: bool = False,
    ) -> None:
        im = atlas_images[slot_name]
        pm = parts_meta[slot_name]
        if use_quad:
            v_loc, uvs, tris = build_quad_mesh(im)
        else:
            v_loc, uvs, tris = build_grid_mesh(im, spacing=spacing)
        v_full = np.column_stack([v_loc[:, 0] + pm["x0"], v_loc[:, 1] + pm["y0"]])
        wpts = px_to_spine_arr(v_full)
        wl = weight_fn(v_full)
        sb.add_slot_mesh(slot_name, slot_name, default_bone, im, wpts, uvs, tris, wl)

    # 2c. 2-bone flexing far pectoral fin (drawn BEHIND torso & jaw!)
    add_cutout_mesh(
        "fin_far", "fin_far_root",
        lambda vf: compute_fin_far_weights(vf, sb.bone_idx["fin_far_root"], sb.bone_idx["fin_far_tip"]),
        spacing=16,
    )

    # 2d. Weighted stretchy cosmic starry throat (`mouth_interior`)
    add_cutout_mesh(
        "mouth_interior", "spine_head",
        lambda vf: compute_mouth_weights(vf, sb.bone_idx["spine_head"], sb.bone_idx["jaw_bone"]),
        spacing=18,
    )

    # 2e. Colossal 9-bone continuous weighted whale torso + tail stock + forked crescent flukes (`torso_mesh`)
    add_cutout_mesh(
        "torso_mesh", "spine_chest",
        lambda vf: compute_torso_weights(vf, sb.bone_idx),
        spacing=18,
    )

    # 2f. Uncanny concentric ochre eye (`eye_iris`)
    add_cutout_mesh(
        "eye_iris", "eye_bone",
        lambda vf: [[(sb.bone_idx["eye_bone"], 1.0)] for _ in range(len(vf))],
        use_quad=True,
    )

    # 2g. Articulated lower jaw + golden chin (`jaw_lower`)
    add_cutout_mesh(
        "jaw_lower", "jaw_bone",
        lambda vf: [[(sb.bone_idx["jaw_bone"], 1.0)] for _ in range(len(vf))],
        spacing=22,
    )

    # 2h. Native targeting arrow front socket (slot index 8, between jaw_lower and fin_near)
    sb.add_empty_slot("ARROW_HIT_FRONT", "ARROW_HIT")

    # 2i. Sweeping 3-bone flexing near pectoral wing (`fin_near`)
    add_cutout_mesh(
        "fin_near", "fin_near_root",
        lambda vf: compute_fin_near_weights(
            vf, sb.bone_idx["fin_near_root"], sb.bone_idx["fin_near_mid"], sb.bone_idx["fin_near_tip"],
        ),
        spacing=18,
    )

    # 2j. Foreground silky 6-bone golden-ochre slipstream ribbon
    add_weighted_ribbon(
        sb, "ribbon_gold", "ribbon_gold", "body_root",
        atlas_images["ribbon_gold"],
        start_spine=px_to_spine_pt(680.0, 540.0), angle_deg=9.0, scale=0.98, n_bones=6, color="ffffffda",
    )

    # 2k. Hand-painted floating chalk doodle stars & crescent moon
    star_specs = [
        ("doodle_star_a", px_to_spine_pt(275.0, 220.0), 0.78),
        ("doodle_star_b", px_to_spine_pt(930.0, 610.0), 0.72),
        ("doodle_crescent", px_to_spine_pt(925.0, 175.0), 0.76),
    ]
    for sname, (wx, wy), sc_f in star_specs:
        bid = sb.add_bone(sname, "body_root", wx, wy)
        im = atlas_images[sname]
        v_loc, uvs, tris = build_quad_mesh(im)
        wpts = np.column_stack([
            wx + (v_loc[:, 0] - im.width * 0.5) * sc_f,
            wy + (im.height * 0.5 - v_loc[:, 1]) * sc_f,
        ])
        sb.add_slot_mesh(sname, sname, sname, im, wpts, uvs, tris, [[(bid, 1.0)] for _ in range(len(v_loc))], color="ffffffdc")

    # 2l. Native ARROW_HIT bone (index 39, child of spine_chest at exact local x=127.5, y=-10.43)
    chest_wx, chest_wy = sb.bone_world[sb.bone_idx["spine_chest"]]
    sb.add_bone("ARROW_HIT", "spine_chest", chest_wx + 127.5, chest_wy - 10.43)

    # 3) Sample all 15 animation clips at 60 FPS with exact gameplay event timestamps!
    anim_specs = [
        ("idle_loop", IDLE_DUR, True, eval_idle, None),
        ("brush_sweep", 1.45, False, wrap_to_idle0(eval_brush_sweep_core, 1.45, 0.08, 0.24), [(0.56, "hit")]),
        ("rewrite_surge", 1.55, False, wrap_to_idle0(eval_rewrite_surge_core, 1.55, 0.08, 0.24), [(0.62, "cast")]),
        ("tail_slam", 1.60, False, wrap_to_idle0(eval_tail_slam_core, 1.60, 0.07, 0.22), [(0.48, "hit"), (0.94, "hit")]),
        ("starry_deluge", 1.85, False, wrap_to_idle0(eval_starry_deluge_core, 1.85, 0.08, 0.28), [(0.42, "cast"), (0.78, "hit")]),
        ("impasto_tide", 1.65, False, wrap_to_idle0(eval_impasto_tide_core, 1.65, 0.07, 0.22), [(0.42, "hit"), (0.74, "hit"), (1.06, "hit")]),
        ("manic_draft", 1.50, False, wrap_to_idle0(eval_manic_draft_core, 1.50, 0.08, 0.24), [(0.60, "cast")]),
        ("twin_cleave", 1.60, False, wrap_to_idle0(eval_twin_cleave_core, 1.60, 0.07, 0.22), [(0.48, "hit"), (0.94, "hit")]),
        ("attack", 1.45, False, wrap_to_idle0(eval_brush_sweep_core, 1.45, 0.08, 0.24), [(0.56, "hit")]),
        ("hurt", 0.55, False, wrap_to_idle0(eval_hurt_core, 0.55, 0.025, 0.14), None),
        ("die", 1.60, False, eval_die, None),
        ("summon", 1.10, False, eval_summon, None),
        ("revive", 1.10, False, eval_revive, None),
        ("cast", 1.55, False, wrap_to_idle0(eval_rewrite_surge_core, 1.55, 0.08, 0.24), [(0.62, "cast")]),
        ("power_up", 1.50, False, wrap_to_idle0(eval_manic_draft_core, 1.50, 0.08, 0.24), [(0.60, "cast")]),
    ]
    durations: dict[str, float] = {}
    for aname, dur, loop, fn, evs in anim_specs:
        sb.sample_animation(aname, dur, loop, fn, events=evs)
        durations[aname] = dur

    spjson, pw, ph, _ = sb.export(atlas_images, OUT_DIR, default_mix=0.15, animations_only="--animations-only" in sys.argv)
    return spjson, atlas_images, durations


# ==============================================================================
# 60Hz Spine Validator + CPU Weighted-Mesh Renderer & 16-Frame Contact Sheet
# ==============================================================================
def eval_curve(keys, t: float, prop: str, default: float = 0.0) -> float:
    if not keys:
        return default
    t0 = keys[0].get("time", 0.0)
    tn = keys[-1].get("time", 0.0)
    if t <= t0:
        return keys[0].get(prop, default)
    if t >= tn:
        return keys[-1].get(prop, default)
    for i in range(len(keys) - 1):
        a, b = keys[i], keys[i + 1]
        ta = a.get("time", 0.0)
        tb = b.get("time", 0.0)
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


def eval_slot_rgba(slot_def: dict, anim_slots: dict, t: float):
    sname = slot_def["name"]
    default_col = parse_hex_rgba(slot_def.get("color", "ffffffff"))
    stl = anim_slots.get(sname)
    if not stl or "rgba" not in stl:
        return default_col
    ks = stl["rgba"]
    if not ks:
        return default_col
    if t <= ks[0].get("time", 0.0):
        return parse_hex_rgba(ks[0]["color"])
    if t >= ks[-1].get("time", 0.0):
        return parse_hex_rgba(ks[-1]["color"])
    for i in range(len(ks) - 1):
        t0 = ks[i].get("time", 0.0)
        t1 = ks[i + 1].get("time", 0.0)
        if t0 <= t <= t1:
            u = (t - t0) / max(t1 - t0, 1e-9)
            c0 = parse_hex_rgba(ks[i]["color"])
            c1 = parse_hex_rgba(ks[i + 1]["color"])
            return tuple(c0[j] + (c1[j] - c0[j]) * u for j in range(4))
    return parse_hex_rgba(ks[-1]["color"])


def eval_setup_world(data: dict) -> dict[str, tuple[float, float, float, float, float, float]]:
    world = {}
    for b in data["bones"]:
        name = b["name"]
        bx, by = b.get("x", 0.0), b.get("y", 0.0)
        br = b.get("rotation", 0.0)
        bsx, bsy = b.get("scaleX", 1.0), b.get("scaleY", 1.0)
        rad = math.radians(br)
        c, s = math.cos(rad), math.sin(rad)
        la, lb, lc, ld = c * bsx, -s * bsy, s * bsx, c * bsy
        if b.get("parent") is None:
            world[name] = (la, lb, lc, ld, bx, by)
        else:
            pa, pb, pc, pd, px, py = world[b["parent"]]
            world[name] = (
                pa * la + pb * lc, pa * lb + pb * ld,
                pc * la + pd * lc, pc * lb + pd * ld,
                pa * bx + pb * by + px, pc * bx + pd * by + py,
            )
    return world


def eval_pose(data: dict, anim_name: str, t: float):
    anim = data["animations"][anim_name]
    bt = anim.get("bones", {})
    world = {}
    neg_scales = []
    nans = 0
    for b in data["bones"]:
        name = b["name"]
        bx, by = b.get("x", 0.0), b.get("y", 0.0)
        br = b.get("rotation", 0.0)
        bsx, bsy = b.get("scaleX", 1.0), b.get("scaleY", 1.0)
        tl = bt.get(name, {})
        if "translate" in tl:
            bx += eval_curve(tl["translate"], t, "x", 0.0)
            by += eval_curve(tl["translate"], t, "y", 0.0)
        if "rotate" in tl:
            br += eval_curve(tl["rotate"], t, "value", 0.0)
        if "scale" in tl:
            bsx *= eval_curve(tl["scale"], t, "x", 1.0)
            bsy *= eval_curve(tl["scale"], t, "y", 1.0)
        if not all(math.isfinite(v) for v in (bx, by, br, bsx, bsy)):
            nans += 1
        if bsx <= 0.0 or bsy <= 0.0:
            neg_scales.append((name, bsx, bsy))
        rad = math.radians(br)
        c, s = math.cos(rad), math.sin(rad)
        la, lb, lc, ld = c * bsx, -s * bsy, s * bsx, c * bsy
        if b.get("parent") is None:
            world[name] = (la, lb, lc, ld, bx, by)
        else:
            pa, pb, pc, pd, px, py = world[b["parent"]]
            world[name] = (
                pa * la + pb * lc, pa * lb + pb * ld,
                pc * la + pd * lc, pc * lb + pd * ld,
                pa * bx + pb * by + px, pc * bx + pd * by + py,
            )
    anim_slots = anim.get("slots", {})
    slot_cols = {s["name"]: eval_slot_rgba(s, anim_slots, t) for s in data["slots"]}
    return world, slot_cols, neg_scales, nans


def deform_mesh(att: dict, bone_names: list[str], world: dict) -> np.ndarray:
    verts = att["vertices"]
    n_uv = len(att["uvs"]) // 2
    out = np.zeros((n_uv, 2), dtype=np.float32)
    idx = 0
    for vi in range(n_uv):
        cnt = int(verts[idx])
        idx += 1
        wx = wy = 0.0
        for _ in range(cnt):
            bi = int(verts[idx])
            lx, ly, w = verts[idx + 1], verts[idx + 2], verts[idx + 3]
            idx += 4
            a, b, c, d, tx, ty = world[bone_names[bi]]
            wx += (a * lx + b * ly + tx) * w
            wy += (c * lx + d * ly + ty) * w
        out[vi, 0] = wx
        out[vi, 1] = wy
    return out


def validate_60hz(data: dict, durations: dict[str, float]) -> dict:
    bone_names = [b["name"] for b in data["bones"]]
    skin = data["skins"][0]["attachments"]
    setup_world = eval_setup_world(data)

    max_w_err = 0.0
    rest_signs: dict[str, np.ndarray] = {}
    tris_map: dict[str, np.ndarray] = {}
    for sl in data["slots"]:
        sname = sl["name"]
        if sname not in skin:
            continue
        att = skin[sname][sname]
        verts = att["vertices"]
        n_uv = len(att["uvs"]) // 2
        idx = 0
        for _ in range(n_uv):
            cnt = int(verts[idx])
            idx += 1
            ws = 0.0
            for _ in range(cnt):
                ws += float(verts[idx + 3])
                idx += 4
            max_w_err = max(max_w_err, abs(ws - 1.0))
        pts0 = deform_mesh(att, bone_names, setup_world)
        tris = np.array(att["triangles"], dtype=np.int32).reshape(-1, 3)
        tris_map[sname] = tris
        p0, p1, p2 = pts0[tris[:, 0]], pts0[tris[:, 1]], pts0[tris[:, 2]]
        area = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
        rest_signs[sname] = np.sign(area)

    total_nans = 0
    total_neg_scales = 0
    total_inversions = 0
    inv_details: list[str] = []
    min_idle_y = float("inf")
    max_idle_y = -float("inf")

    idle0_world, _, _, _ = eval_pose(data, "idle_loop", 0.0)
    max_loop_err = 0.0
    max_boundary_err = 0.0

    for aname, dur in durations.items():
        n_f = max(2, int(round(dur * 60.0)))
        for k in range(n_f + 1):
            t = dur * k / n_f
            world, slot_cols, negs, nans = eval_pose(data, aname, t)
            total_nans += nans
            total_neg_scales += len(negs)
            for sl in data["slots"]:
                sname = sl["name"]
                if sname not in skin:
                    continue
                if slot_cols[sname][3] < 0.02:
                    continue
                att = skin[sname][sname]
                pts = deform_mesh(att, bone_names, world)
                tris = tris_map[sname]
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
                flipped = (np.sign(area) * rest_signs[sname] < 0) & (np.abs(area) > 1.0)
                if flipped.any():
                    cnt_f = int(flipped.sum())
                    total_inversions += cnt_f
                    if len(inv_details) < 10:
                        inv_details.append(f"{aname}@{t:.2f}s:{sname}({cnt_f})")
                if aname == "idle_loop" and sname in ("torso_mesh", "fin_near", "fin_far", "jaw_lower"):
                    min_idle_y = min(min_idle_y, float(pts[:, 1].min()))
                    max_idle_y = max(max_idle_y, float(pts[:, 1].max()))

        w_start, _, _, _ = eval_pose(data, aname, 0.0)
        w_end, _, _, _ = eval_pose(data, aname, dur)
        if aname == "idle_loop":
            for bn in bone_names:
                d = math.hypot(w_start[bn][4] - w_end[bn][4], w_start[bn][5] - w_end[bn][5])
                max_loop_err = max(max_loop_err, d)
        elif aname not in ("die", "summon", "revive"):
            for bn in bone_names:
                ds = math.hypot(w_start[bn][4] - idle0_world[bn][4], w_start[bn][5] - idle0_world[bn][5])
                de = math.hypot(w_end[bn][4] - idle0_world[bn][4], w_end[bn][5] - idle0_world[bn][5])
                max_boundary_err = max(max_boundary_err, ds, de)
        elif aname in ("summon", "revive"):
            for bn in bone_names:
                de = math.hypot(w_end[bn][4] - idle0_world[bn][4], w_end[bn][5] - idle0_world[bn][5])
                max_boundary_err = max(max_boundary_err, de)

    required_events = {
        "brush_sweep": [(0.56, "hit")],
        "rewrite_surge": [(0.62, "cast")],
        "tail_slam": [(0.48, "hit"), (0.94, "hit")],
        "starry_deluge": [(0.42, "cast"), (0.78, "hit")],
        "impasto_tide": [(0.42, "hit"), (0.74, "hit"), (1.06, "hit")],
        "manic_draft": [(0.60, "cast")],
        "twin_cleave": [(0.48, "hit"), (0.94, "hit")],
        "attack": [(0.56, "hit")],
        "cast": [(0.62, "cast")],
        "power_up": [(0.60, "cast")],
    }
    event_mismatches = []
    for aname, expected in required_events.items():
        actual = [(round(float(e["time"]), 4), e["name"]) for e in data["animations"][aname].get("events", [])]
        if actual != expected:
            event_mismatches.append((aname, expected, actual))

    report = {
        "bones": len(bone_names),
        "slots": len(data["slots"]),
        "animations": len(data["animations"]),
        "max_weight_err": round(max_w_err, 6),
        "nans": total_nans,
        "neg_scales": total_neg_scales,
        "tri_inversions_60hz": total_inversions,
        "inv_samples": inv_details,
        "idle_loop_closure_px": round(max_loop_err, 4),
        "boundary_continuity_px": round(max_boundary_err, 4),
        "idle_min_y_spine": round(min_idle_y, 1),
        "idle_max_y_spine": round(max_idle_y, 1),
        "idle_min_y_scene_056": round(min_idle_y * 0.56, 1),
        "idle_max_y_scene_056": round(max_idle_y * 0.56, 1),
        "event_mismatches": event_mismatches,
    }
    print("60HZ VALIDATOR REPORT:", json.dumps(report, indent=2))
    assert total_nans == 0, "NaN found!"
    assert total_neg_scales == 0, "Negative scale found!"
    assert total_inversions == 0, f"Triangle inversions found: {total_inversions} {inv_details}"
    assert max_w_err < 1e-3, f"Weight err too high: {max_w_err}"
    assert len(event_mismatches) == 0, f"Event mismatch: {event_mismatches}"
    assert max_loop_err < 0.5, f"Idle loop closure drift: {max_loop_err}"
    assert max_boundary_err < 0.5, f"Boundary continuity drift: {max_boundary_err}"
    return report


def render_frame(
    data: dict,
    parts_np: dict[str, np.ndarray],
    anim_name: str,
    t: float,
    W: int = 560,
    H: int = 380,
    scale: float = 0.242,
    ox: int = 324,
    oy: int = 342,
) -> np.ndarray:
    bone_names = [b["name"] for b in data["bones"]]
    world, slot_cols, _, _ = eval_pose(data, anim_name, t)
    yy = np.linspace(0.0, 1.0, H, dtype=np.float32)[:, None, None]
    top_c = np.array([18.0, 24.0, 48.0], dtype=np.float32)
    bot_c = np.array([34.0, 34.0, 52.0], dtype=np.float32)
    canvas = np.broadcast_to(top_c * (1.0 - yy) + bot_c * yy, (H, W, 3)).copy()
    canvas[oy:oy + 1, :, :] = np.array([96.0, 108.0, 138.0], dtype=np.float32)

    skin = data["skins"][0]["attachments"]
    for slot in data["slots"]:
        sname = slot["name"]
        if sname not in skin:
            continue
        r, g, b, alpha = slot_cols[sname]
        if alpha < 0.015:
            continue
        att = skin[sname][sname]
        img = parts_np[att["path"]]
        ih, iw = img.shape[:2]
        uvs = np.array(att["uvs"], dtype=np.float32).reshape(-1, 2)
        src_pts = np.stack([uvs[:, 0] * iw, uvs[:, 1] * ih], axis=1)
        pts_w = deform_mesh(att, bone_names, world)
        dst_pts = np.stack([ox + pts_w[:, 0] * scale, oy - pts_w[:, 1] * scale], axis=1).astype(np.float32)
        tris = np.array(att["triangles"], dtype=np.int32).reshape(-1, 3)
        tint = np.array([r, g, b], dtype=np.float32)

        bx0 = max(0, int(math.floor(dst_pts[:, 0].min())))
        bx1 = min(W, int(math.ceil(dst_pts[:, 0].max())) + 1)
        by0 = max(0, int(math.floor(dst_pts[:, 1].min())))
        by1 = min(H, int(math.ceil(dst_pts[:, 1].max())) + 1)
        if bx1 <= bx0 or by1 <= by0:
            continue
        bw, bh = bx1 - bx0, by1 - by0
        slot_col = np.zeros((bh, bw, 3), dtype=np.float32)
        slot_a = np.zeros((bh, bw, 1), dtype=np.float32)

        for tri in tris:
            s_tri = src_pts[tri]
            d_tri = dst_pts[tri]
            x0 = max(bx0, int(math.floor(d_tri[:, 0].min())))
            x1 = min(bx1, int(math.ceil(d_tri[:, 0].max())) + 1)
            y0 = max(by0, int(math.floor(d_tri[:, 1].min())))
            y1 = min(by1, int(math.ceil(d_tri[:, 1].max())) + 1)
            if x1 <= x0 or y1 <= y0:
                continue
            sx0 = max(0, int(math.floor(s_tri[:, 0].min())) - 1)
            sx1 = min(iw, int(math.ceil(s_tri[:, 0].max())) + 2)
            sy0 = max(0, int(math.floor(s_tri[:, 1].min())) - 1)
            sy1 = min(ih, int(math.ceil(s_tri[:, 1].max())) + 2)
            if sx1 <= sx0 or sy1 <= sy0:
                continue
            src_patch = img[sy0:sy1, sx0:sx1]
            s_loc = s_tri - np.array([sx0, sy0], dtype=np.float32)
            d_loc = d_tri - np.array([x0, y0], dtype=np.float32)
            M = cv2.getAffineTransform(s_loc, d_loc)
            tw, th = x1 - x0, y1 - y0
            warped = cv2.warpAffine(
                src_patch, M, (tw, th),
                flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
            )
            mask = np.zeros((th, tw), dtype=np.uint8)
            cv2.fillConvexPoly(mask, np.round(d_loc).astype(np.int32), 255)
            m = (mask > 0)
            if not m.any():
                continue
            wa = (warped[:, :, 3:4].astype(np.float32) / 255.0) * alpha
            wc = warped[:, :, :3].astype(np.float32) * tint
            ly0, lx0 = y0 - by0, x0 - bx0
            cur_a = slot_a[ly0:ly0 + th, lx0:lx0 + tw]
            upd = m[:, :, None] & (wa > cur_a)
            slot_col[ly0:ly0 + th, lx0:lx0 + tw] = np.where(upd, wc, slot_col[ly0:ly0 + th, lx0:lx0 + tw])
            slot_a[ly0:ly0 + th, lx0:lx0 + tw] = np.where(upd, wa, cur_a)

        canvas[by0:by1, bx0:bx1] = canvas[by0:by1, bx0:bx1] * (1.0 - slot_a) + slot_col * slot_a

    out_u8 = np.clip(canvas, 0, 255).astype(np.uint8)
    cv2.putText(out_u8, "floor y=0", (W - 76, oy - 4), cv2.FONT_HERSHEY_SIMPLEX, 0.36, (125, 138, 170), 1, cv2.LINE_AA)
    return out_u8


def render_16frame_contact_sheet(data: dict, atlas_images: dict[str, Image.Image]) -> None:
    parts_np = {k: np.array(v.convert("RGBA")) for k, v in atlas_images.items()}
    poses = [
        ("idle_loop @ 0.00s (swim crest)", "idle_loop", 0.00),
        ("idle_loop @ 2.35s (blink + fluke)", "idle_loop", 2.35),
        ("brush_sweep @ 0.34s (sonic inhale)", "brush_sweep", 0.34),
        ("brush_sweep @ 0.56s (SONIC PULSE!)", "brush_sweep", 0.56),
        ("rewrite_surge @ 0.62s (CAST! choir roar)", "rewrite_surge", 0.62),
        ("tail_slam @ 0.48s (FLUKES SONIC 1)", "tail_slam", 0.48),
        ("tail_slam @ 0.94s (FLUKES SONIC 2)", "tail_slam", 0.94),
        ("starry_deluge @ 0.42s (VACUUM INHALE)", "starry_deluge", 0.42),
        ("starry_deluge @ 0.80s (ORGAN CANNON!)", "starry_deluge", 0.80),
        ("impasto_tide @ 0.42s (ARPEGGIO 1)", "impasto_tide", 0.42),
        ("impasto_tide @ 1.06s (ARPEGGIO 3)", "impasto_tide", 1.06),
        ("twin_cleave @ 0.48s (SONIC BEAT 1)", "twin_cleave", 0.48),
        ("twin_cleave @ 0.94s (SONIC BEAT 2)", "twin_cleave", 0.94),
        ("manic_draft @ 0.60s (CAST! S-shell)", "manic_draft", 0.60),
        ("hurt @ 0.06s (knockback recoil)", "hurt", 0.06),
        ("die @ 0.85s (capsize dissolve)", "die", 0.85),
    ]
    W, H = 560, 380
    panels = []
    for label, aname, t in poses:
        fr = render_frame(data, parts_np, aname, t, W=W, H=H)
        cv2.rectangle(fr, (0, 0), (W, 26), (14, 18, 30), -1)
        cv2.putText(fr, label, (10, 18), cv2.FONT_HERSHEY_SIMPLEX, 0.48, (248, 224, 146), 1, cv2.LINE_AA)
        cv2.rectangle(fr, (0, 0), (W - 1, H - 1), (58, 68, 96), 1)
        panels.append(fr)

    sheet = np.vstack([
        np.hstack(panels[0:4]),
        np.hstack(panels[4:8]),
        np.hstack(panels[8:12]),
        np.hstack(panels[12:16]),
    ])
    CONTACT_SHEET_LOCAL.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sheet).save(CONTACT_SHEET_LOCAL)
    print(f"SAVED 16-frame contact sheet ({sheet.shape[1]}x{sheet.shape[0]}): {CONTACT_SHEET_LOCAL}")
    try:
        CONTACT_SHEET_ARTIFACT.parent.mkdir(parents=True, exist_ok=True)
        Image.fromarray(sheet).save(CONTACT_SHEET_ARTIFACT)
        print(f"SAVED artifact contact sheet: {CONTACT_SHEET_ARTIFACT}")
    except PermissionError:
        print(f"NOTE: skipped external artifact mirror (sandbox): {CONTACT_SHEET_ARTIFACT}")


def main() -> None:
    spjson, atlas_images, durations = build_rig()
    report = validate_60hz(spjson, durations)
    (WORK / "validation_report.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    render_16frame_contact_sheet(spjson, atlas_images)


if __name__ == "__main__":
    main()
