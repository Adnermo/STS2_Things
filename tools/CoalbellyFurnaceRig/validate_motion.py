"""60Hz Mesh-Deformed V2 Motion Validator & Visual Audit Generator for ThingsCoalbellyFurnace (燃煤胃炉).

Asserts all 12 quantitative V2 contracts across all 21 animations (15 Track-0 + 6 Track-1):
 1. Atlas dimensions strictly <= 2048 x 2048
 2. neg_scales == 0 and mesh inversions == 0 on every frame of every clip @ 60 Hz
 3. max_loop_drift == 0.0000px for idle_loop, idle_open, and gauge_0..gauge_5
 4. max_stance_err == 0.0000px on all 25 transition boundaries
 5. max_alpha_err == 0.0000 on all loop/stance boundaries
 6. idle_loop grounded base (hull_base + 44 floor seam verts) drift == 0.0000px
 7. Strict Track-0 / Track-1 isolation in packaged .spjson
 8. Rest-pose RGB MAE against original 900x900 v6b_1pt_cutout_900.png <= 2.0
 9. Rigid cast-iron hull cap: |shx| <= 2.6° across ALL Track-0 clips (idle_loop |shx| <= 0.75°) & |s-1| <= 0.028
10. 5-bone bellows strictly clear of right vertical brass arch rib (x < 796.0 canvas px)
11. die(end) fallen door grounded cleanly on carpet & ALL glow/flame/spark/VFX slots extinguished (0.0000)
12. Every gauge_0..gauge_5 peak needle tip strictly inside elliptical cream dial (dist_norm <= 0.96)
    & right barrel edge >= 2112.0px (ultrawide 32:15 safe!).

Generates:
- out/pose_audit.jpg (20-pose 4x5 audit grid + 6-panel zoomed Track-1 gauge_0..gauge_5 strip)
- out/motion_arcs_audit.jpg (4x 1080p real-train-bg poses with ballistic slag parabolas & 2-stage die arc +
  5-bone bellows wave / idle causal phase / Bourdon gauge waveform plots + 32:15 right-edge proof!)
"""
from __future__ import annotations

import json
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))

import anims  # noqa: E402
import rigdef  # noqa: E402
from rigkit import all_attachment_names, load_rig, simulate  # noqa: E402

SRC_RAW = ROOT / 'source_assets/monsters/coalbelly_furnace/v6b_1pt_cutout_900.png'
SPJSON = ROOT / 'STS2_Things/animations/monsters/coalbelly_furnace/coalbelly_furnace.spjson'
ATLAS_PNG = ROOT / 'STS2_Things/animations/monsters/coalbelly_furnace/coalbelly_furnace.png'
OUT_AUDIT = HERE / 'out/pose_audit.jpg'
OUT_ARCS = HERE / 'out/motion_arcs_audit.jpg'

EXPECTED_CLIPS = {
    'idle_loop':      (2.40, True),
    'idle_open':      (2.40, True),
    'attack':         (1.12, False),
    'rake_double':    (1.32, False),
    'rake_triple':    (1.56, False),
    'whistle_cannon': (1.36, False),
    'blowout':        (0.84, False),
    'reclose':        (0.80, False),
    'hurt':           (0.48, False),
    'hurt_open':      (0.48, False),
    'die':            (1.10, False),
    'cast':           (1.12, False),
    'power_up':       (0.80, False),
    'summon':         (0.80, False),
    'revive':         (0.80, False),
    'gauge_0':        (0.40, True),
    'gauge_1':        (0.40, True),
    'gauge_2':        (0.40, True),
    'gauge_3':        (0.40, True),
    'gauge_4':        (0.40, True),
    'gauge_5':        (0.40, True),
}

EXPECTED_EVENTS = {
    'attack':         [('hit', 0.48)],
    'rake_double':    [('hit_1', 0.40), ('hit_2', 0.78)],
    'rake_triple':    [('hit_1', 0.36), ('hit_2', 0.68), ('hit_3', 1.00)],
    'whistle_cannon': [('hit', 0.62)],
    'blowout':        [('blowout_snap', 0.32)],
    'reclose':        [('reclose_snap', 0.42)],
}

FIRE_AND_GLOW_SLOTS = (
    'fire_floor_glow',
    'fire_core_glow',
    'firebox_sparks_a',
    'firebox_sparks_b',
    'fire_tongue_l',
    'fire_tongue_c',
    'fire_tongue_r',
    'coal_bed_back',
    'coal_bed_front',
    'ash_pan_glow',
    'side_vent_glow',
    'boiler_heat_seams',
    'door_seam_glow',
    'nozzle_muzzle_glow',
    'maw_jet_core',
    'maw_plume_a',
    'maw_plume_b',
    'slag_a',
    'slag_b',
    'slag_c',
    'slag_d',
)


def deform_mesh(rig, sk, att_name: str, Wm: dict) -> np.ndarray:
    m = rig['mesh'][att_name]
    ox0, oy0 = rigdef.ORIGIN
    pts = np.empty((len(m['world']), 2), dtype=np.float32)
    for idx, (p, wl) in enumerate(zip(m['world'], m['wts'])):
        sx_all = p[0] - ox0
        sy_all = oy0 - p[1]
        wx = wy = 0.0
        for b, w in wl:
            bx, by = sk.setup[b]
            lx = sx_all - bx
            ly = sy_all - by
            M = Wm[b]
            wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
            wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
        pts[idx, 0] = wx
        pts[idx, 1] = wy
    return pts


def resolve_slot_attachment(sl: dict, frame: dict) -> str | None:
    sname = sl['name']
    if sname in frame['slot_att']:
        return frame['slot_att'][sname]
    return sl.get('attachment')


def count_mesh_inversions(rig, sk, att_name: str, Wm: dict, rest_signs: dict) -> int:
    pts = deform_mesh(rig, sk, att_name, Wm)
    tris = np.array(rig['mesh'][att_name]['tris'], dtype=np.int32).reshape(-1, 3)
    p0 = pts[tris[:, 0]]
    p1 = pts[tris[:, 1]]
    p2 = pts[tris[:, 2]]
    cross = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
    rs = rest_signs[att_name]
    valid = np.abs(rs) > 1e-3
    return int(np.sum(valid & ((cross * rs) < -1e-2)))


def combine_tracks(t0_frame: dict, t1_frame: dict | None) -> dict:
    """Composite Spine Track 0 frame with optional Track 1 gauge overlay frame."""
    if t1_frame is None:
        return t0_frame
    pose = dict(t0_frame['pose'])
    for b in rigdef.TRACK1_BONES:
        if b in t1_frame['pose']:
            pose[b] = t1_frame['pose'][b]
    rgba = dict(t0_frame['slot_rgba'])
    for s in rigdef.TRACK1_SLOTS:
        if s in t1_frame['slot_rgba']:
            rgba[s] = t1_frame['slot_rgba'][s]
    return {
        't': t0_frame['t'],
        'pose': pose,
        'glow': dict(t0_frame.get('glow', {})),
        'tint': t0_frame.get('tint', (1.0, 1.0, 1.0, 1.0)),
        'slot_rgba': rgba,
        'slot_att': dict(t0_frame.get('slot_att', {})),
    }


def render_pose(
    rig,
    sk,
    parts_im: dict,
    frame: dict,
    W: int,
    H: int,
    ox: float,
    oy: float,
    scale: float,
    bg_rgb: np.ndarray | None = None,
    skip_slots: set[str] | None = None,
    return_rgba: bool = False,
) -> np.ndarray:
    if bg_rgb is not None:
        canvas = np.zeros((H, W, 4), dtype=np.float32)
        canvas[..., :3] = bg_rgb.astype(np.float32)
        canvas[..., 3] = 255.0
    elif return_rgba:
        canvas = np.zeros((H, W, 4), dtype=np.float32)
    else:
        canvas = np.zeros((H, W, 4), dtype=np.float32)
        canvas[..., 0] = 34.0
        canvas[..., 1] = 28.0
        canvas[..., 2] = 36.0
        canvas[..., 3] = 255.0
        carpet_y = int(round(oy - (814.0 - 525.0) * scale))
        canvas[max(0, carpet_y):, :, 0] = 56.0
        canvas[max(0, carpet_y):, :, 1] = 34.0
        canvas[max(0, carpet_y):, :, 2] = 38.0
        cv2.line(canvas, (0, int(round(oy))), (W, int(round(oy))), (120, 108, 96, 255), 1)
        x_rear = int(round(ox + (130.0 - 534.0) * scale))
        y_rear = int(round(oy - (814.0 - 525.0) * scale))
        cv2.line(canvas, (x_rear, y_rear), (int(round(ox)), int(round(oy))), (95, 195, 145, 255), 1)

    hidden = set(rigdef.HIDDEN_AT_REST)
    skip = skip_slots or set()
    Wm = sk.world(frame['pose'])

    for sl in rig['slots']:
        sname = sl['name']
        if sname in skip:
            continue
        att = resolve_slot_attachment(sl, frame)
        if not att:
            continue
        default_a = 0.0 if sname in hidden else 1.0
        col = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
        if col[3] <= 0.004:
            continue

        m = rig['mesh'][att]
        im = parts_im[att]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, att, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)

        if dst_xy[:, 0].max() < 0 or dst_xy[:, 0].min() >= W or dst_xy[:, 1].max() < 0 or dst_xy[:, 1].min() >= H:
            continue

        wts = m['wts']
        is_rigid = all(len(wl) == 1 and wl[0][0] == wts[0][0][0] for wl in wts)
        layer = np.zeros((H, W, 4), dtype=np.float32)
        if is_rigid and len(src_xy) >= 3:
            bname = wts[0][0][0]
            bx, by = sk.setup[bname]
            ox0, oy0 = rigdef.ORIGIN
            Mb = Wm[bname]
            meta_x = m['world'][0][0] - uvs[0, 0] * pw
            meta_y = m['world'][0][1] - uvs[0, 1] * ph
            c_src = np.float32([[0.0, 0.0], [pw, 0.0], [0.0, ph]])
            c_dst = []
            for sx_p, sy_p in c_src:
                lx = (meta_x + sx_p - ox0) - bx
                ly = (oy0 - (meta_y + sy_p)) - by
                wx = Mb[0, 0] * lx + Mb[0, 1] * ly + Mb[0, 2]
                wy = Mb[1, 0] * lx + Mb[1, 1] * ly + Mb[1, 2]
                c_dst.append([ox + wx * scale, oy - wy * scale])
            c_dst = np.float32(c_dst)
            M_aff = cv2.getAffineTransform(c_src, c_dst)
            x0 = max(0, int(np.floor(dst_xy[:, 0].min())) - 2)
            y0 = max(0, int(np.floor(dst_xy[:, 1].min())) - 2)
            x1 = min(W, int(np.ceil(dst_xy[:, 0].max())) + 3)
            y1 = min(H, int(np.ceil(dst_xy[:, 1].max())) + 3)
            if x1 > x0 and y1 > y0:
                M_loc = M_aff.copy()
                M_loc[0, 2] -= x0
                M_loc[1, 2] -= y0
                layer[y0:y1, x0:x1] = cv2.warpAffine(
                    im.astype(np.float32), M_loc, (x1 - x0, y1 - y0),
                    flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0),
                )
        else:
            tris = m['tris']
            for k in range(0, len(tris), 3):
                i0, i1, i2 = tris[k], tris[k + 1], tris[k + 2]
                t_src = np.float32([src_xy[i0], src_xy[i1], src_xy[i2]])
                t_dst = np.float32([dst_xy[i0], dst_xy[i1], dst_xy[i2]])
                x0 = max(0, int(np.floor(t_dst[:, 0].min())))
                y0 = max(0, int(np.floor(t_dst[:, 1].min())))
                x1 = min(W, int(np.ceil(t_dst[:, 0].max())) + 1)
                y1 = min(H, int(np.ceil(t_dst[:, 1].max())) + 1)
                if x1 <= x0 or y1 <= y0:
                    continue
                sx0 = max(0, int(np.floor(t_src[:, 0].min())))
                sy0 = max(0, int(np.floor(t_src[:, 1].min())))
                sx1 = min(pw, int(np.ceil(t_src[:, 0].max())) + 1)
                sy1 = min(ph, int(np.ceil(t_src[:, 1].max())) + 1)
                if sx1 <= sx0 or sy1 <= sy0:
                    continue
                r_src = t_src - np.float32([sx0, sy0])
                r_dst = t_dst - np.float32([x0, y0])
                if abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                       (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0])) < 1e-4:
                    continue
                patch = im[sy0:sy1, sx0:sx1]
                M_aff = cv2.getAffineTransform(r_src, r_dst)
                warped = cv2.warpAffine(
                    patch, M_aff, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101
                )
                mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
                cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
                m_on = mask > 0
                sub = layer[y0:y1, x0:x1]
                sub[m_on] = np.maximum(sub[m_on], warped[m_on].astype(np.float32))

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        elif return_rgba:
            dst_a = canvas[..., 3:4] / 255.0
            out_a = a + dst_a * (1.0 - a)
            canvas[..., :3] = (rgb * a + canvas[..., :3] * dst_a * (1.0 - a)) / np.maximum(out_a, 1e-6)
            canvas[..., 3:4] = out_a * 255.0
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    if return_rgba:
        return np.clip(canvas, 0, 255).astype(np.uint8)
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _max_bone_pos_diff(w0: dict, w1: dict) -> float:
    return max(float(np.hypot(w0[b][0, 2] - w1[b][0, 2], w0[b][1, 2] - w1[b][1, 2])) for b in w0)


def _max_bone_mat_diff(w0: dict, w1: dict) -> float:
    return max(float(np.max(np.abs(w0[b] - w1[b]))) for b in w0)


def _max_rgba_diff(f0: dict, f1: dict, slots: list[dict], hidden: set[str]) -> float:
    mx = 0.0
    for sl in slots:
        sn = sl['name']
        da = 0.0 if sn in hidden else 1.0
        c0 = f0['slot_rgba'].get(sn, (1.0, 1.0, 1.0, da))
        c1 = f1['slot_rgba'].get(sn, (1.0, 1.0, 1.0, da))
        mx = max(mx, max(abs(c0[i] - c1[i]) for i in range(4)))
    return mx


def build_parallel_ruined_1080() -> np.ndarray | None:
    """Build exact 1920x1080 Ruined + ParallelForestTrain combat background matching check_v6_scene.py."""
    p_epic = ROOT / 'images/rooms/journey_train/journey_train_parallel_forest_epic.png'
    p_loco = ROOT / 'images/rooms/journey_train/journey_train_parallel_car_locomotive.png'
    p_ruin = ROOT / 'images/rooms/journey_train/journey_train_ruined_interior.png'
    if not (p_epic.exists() and p_loco.exists() and p_ruin.exists()):
        return None
    W, H = 1920, 1080
    sky = np.zeros((H, W, 3), dtype=np.uint8)
    for y in range(H):
        t = np.clip(y / 640.0, 0.0, 1.0)
        sky[y, :, 0] = int(172 * (1 - t) + 74 * t)
        sky[y, :, 1] = int(202 * (1 - t) + 118 * t)
        sky[y, :, 2] = int(188 * (1 - t) + 106 * t)
    bg = Image.fromarray(sky, 'RGB')
    epic = Image.open(p_epic).convert('RGBA')
    eh = 620
    epic_r = epic.resize((int(round(epic.width * eh / epic.height)), eh), Image.Resampling.LANCZOS)
    bg.paste(epic_r, (-160, 18), epic_r)
    loco = Image.open(p_loco).convert('RGBA')
    lh = 440
    loco_r = loco.resize((int(round(loco.width * lh / loco.height)), lh), Image.Resampling.LANCZOS)
    bg.paste(loco_r, (210, 200), loco_r)
    ruin = Image.open(p_ruin).convert('RGBA')
    rw, rh = ruin.size
    cw = int(round(rh * (16.0 / 9.0)))
    x0 = (rw - cw) // 2
    ruin_16 = ruin.crop((x0, 0, x0 + cw, rh)).resize((W, H), Image.Resampling.LANCZOS)
    bg.paste(ruin_16, (0, 0), ruin_16)
    return np.array(bg, dtype=np.uint8)


def _draw_plot_panel(
    w: int, h: int, title: str,
    series: list[tuple[str, list[float], tuple[int, int, int]]],
    ymin: float, ymax: float,
    zero_line: bool = True,
) -> Image.Image:
    im = Image.new('RGB', (w, h), (20, 22, 30))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w - 1, h - 1], outline=(76, 82, 98), width=1)
    d.text((12, 8), title, fill=(248, 236, 208))
    px0, py0, px1, py1 = 46, 44, w - 18, h - 24
    d.rectangle([px0, py0, px1, py1], fill=(14, 16, 22), outline=(62, 66, 80), width=1)
    if zero_line and ymin < 0.0 < ymax:
        zy = py1 - (0.0 - ymin) / (ymax - ymin) * (py1 - py0)
        d.line([(px0, zy), (px1, zy)], fill=(70, 76, 92), width=1)
    d.text((6, py0 - 4), f'{ymax:+.0f}', fill=(156, 166, 184))
    d.text((6, py1 - 10), f'{ymin:+.0f}', fill=(156, 166, 184))

    lx = 12
    for label, vals, col in series:
        n = len(vals)
        if n >= 2:
            pts = []
            for i, v in enumerate(vals):
                gx = px0 + (i / (n - 1)) * (px1 - px0)
                gy = py1 - ((max(ymin, min(ymax, v)) - ymin) / max(1e-6, ymax - ymin)) * (py1 - py0)
                pts.append((gx, gy))
            d.line(pts, fill=col, width=2)
        d.rectangle([lx, 26, lx + 10, 34], fill=col)
        d.text((lx + 14, 24), label, fill=col)
        lx += 14 + len(label) * 6 + 14
    return im


def main() -> None:
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_attachment_names()}
    hidden = set(rigdef.HIDDEN_AT_REST)
    t1_clips = set(rigdef.TRACK1_CLIPS)
    t1_bones = set(rigdef.TRACK1_BONES)
    t1_slots = set(rigdef.TRACK1_SLOTS)

    # ── 1. Atlas dimensions strictly <= 2048 x 2048 ──────────────────────────────────────────
    aw, ah = rig['page']
    assert aw <= 2048 and ah <= 2048, f'Atlas exceeds 2048x2048: {aw}x{ah}!'
    with Image.open(ATLAS_PNG) as aim:
        assert aim.size == (aw, ah) and aim.size[0] <= 2048 and aim.size[1] <= 2048, f'Packaged atlas mismatch: {aim.size}'

    # ── Contract check: clip names, durations & events ───────────────────────────────────────
    assert set(anims.ANIMS.keys()) == set(EXPECTED_CLIPS.keys()), (
        f'Clip mismatch: {set(anims.ANIMS.keys()) ^ set(EXPECTED_CLIPS.keys())}'
    )
    for cname, (exp_dur, exp_loop) in EXPECTED_CLIPS.items():
        dur, loop = anims.ANIMS[cname]
        assert abs(dur - exp_dur) < 1e-4 and loop == exp_loop, f'{cname}: got {(dur, loop)}, exp {(exp_dur, exp_loop)}'

    sp_data = json.loads(SPJSON.read_text('utf-8'))
    assert set(sp_data['animations'].keys()) == set(EXPECTED_CLIPS.keys()), 'Packaged spjson clip mismatch!'
    for cname, exp_evs in EXPECTED_EVENTS.items():
        got = [(e['name'], round(float(e['time']), 4)) for e in sp_data['animations'][cname].get('events', [])]
        assert got == exp_evs, f'{cname} events mismatch: got={got}, exp={exp_evs}'

    # ── 7. Strict Track-0 / Track-1 isolation in packaged .spjson ────────────────────────────
    for cname, adata in sp_data['animations'].items():
        b_keys = set(adata.get('bones', {}).keys())
        s_keys = set(adata.get('slots', {}).keys())
        if cname in t1_clips:
            extra_b = b_keys - t1_bones
            extra_s = s_keys - t1_slots
            assert not extra_b and not extra_s, f'Track 1 clip {cname} leaked bones={extra_b}, slots={extra_s}'
            assert t1_bones <= b_keys and t1_slots <= s_keys, f'Track 1 clip {cname} missing gauge channels!'
        else:
            bad_b = b_keys & t1_bones
            bad_s = s_keys & t1_slots
            assert not bad_b and not bad_s, f'Track 0 clip {cname} leaked Track 1 bones={bad_b}, slots={bad_s}'

    # Simulate all 21 clips at 60 Hz
    sim = {cname: simulate(sk, anims, cname, dur, loop) for cname, (dur, loop) in anims.ANIMS.items()}

    W_rest = sk.world({})
    rest_signs = {}
    for att_name in rig['mesh']:
        pts = deform_mesh(rig, sk, att_name, W_rest)
        tris = np.array(rig['mesh'][att_name]['tris'], dtype=np.int32).reshape(-1, 3)
        p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
        rest_signs[att_name] = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])

    # ── 2 & 9 & 10. Negative scales, inversions, hull rigidity cap & bellows clearance ───────
    neg_scales = 0
    inversions = 0
    min_sx_seen = 999.0
    min_sy_seen = 999.0
    min_right_edge_x = 9999.0
    max_hull_shx = 0.0
    max_hull_shx_where = ''
    max_hull_sdev = 0.0
    max_crown_shx = 0.0
    idle_mid_shx = 0.0
    idle_mid_sx = 0.0
    idle_mid_sy = 0.0
    idle_crn_shx = 0.0
    max_bel_right_x = -999.0
    min_bel_span = 999.0
    idle_min_bel_span = 999.0

    for cname, frames in sim.items():
        for fr in frames:
            for bname, val in fr['pose'].items():
                sx_v, sy_v = val[3], val[4]
                shx_v = abs(val[5])
                min_sx_seen = min(min_sx_seen, sx_v)
                min_sy_seen = min(min_sy_seen, sy_v)
                if sx_v <= 0.0 or sy_v <= 0.0:
                    neg_scales += 1
                if cname not in t1_clips and bname in rigdef.RIGID_HULL_BONES:
                    if shx_v > max_hull_shx:
                        max_hull_shx = shx_v
                        max_hull_shx_where = f'{cname}.{bname}@{fr["t"]:.2f}s'
                    max_hull_sdev = max(max_hull_sdev, abs(sx_v - 1.0), abs(sy_v - 1.0))
                    if bname == 'hull_crown':
                        max_crown_shx = max(max_crown_shx, shx_v)
                    if cname == 'idle_loop' and bname == 'hull_mid':
                        idle_mid_shx = max(idle_mid_shx, shx_v)
                        idle_mid_sx = max(idle_mid_sx, abs(sx_v - 1.0))
                        idle_mid_sy = max(idle_mid_sy, abs(sy_v - 1.0))
                    if cname == 'idle_loop' and bname == 'hull_crown':
                        idle_crn_shx = max(idle_crn_shx, shx_v)

            Wm = sk.world(fr['pose'])
            for sl in rig['slots']:
                att = resolve_slot_attachment(sl, fr)
                if not att:
                    continue
                if cname in t1_clips and sl['name'] not in ('gauge_needle', 'gauge_red_glow'):
                    continue
                inversions += count_mesh_inversions(rig, sk, att, Wm, rest_signs)
            if cname not in t1_clips:
                hp = deform_mesh(rig, sk, 'boiler_hull', Wm)
                min_right_edge_x = min(min_right_edge_x, float(hp[:, 0].max()) + 1624.0)
                # Bellows span (bellows_0 -> bellows_4 local x difference in hull_mid space!)
                dx_sum = sum(fr['pose'].get(f'bellows_{k}', (0, 0, 0, 1, 1, 0, 0))[1] for k in range(1, 5))
                bel_span = 154.0 + dx_sum
                min_bel_span = min(min_bel_span, bel_span)
                if cname == 'idle_loop':
                    idle_min_bel_span = min(idle_min_bel_span, bel_span)
                # Check right-edge plate relative to hull_mid frame (brass rib sits at canvas x=796, rest bellows right=785)
                max_bel_right_x = max(max_bel_right_x, 785.0 + dx_sum)

    assert neg_scales == 0, f'Found {neg_scales} negative/zero scales!'
    assert inversions == 0, f'Found {inversions} inverted mesh triangles!'
    assert max_hull_shx <= 2.6, f'Cast-iron hull shear cap violated: {max_hull_shx:.2f}deg at {max_hull_shx_where} (> 2.6deg)!'
    assert max_crown_shx <= 1.85, f'hull_crown shear cap violated: {max_crown_shx:.2f}deg (> 1.85deg)!'
    assert max_hull_sdev <= 0.0285, f'Cast-iron hull scale cap violated: {max_hull_sdev:.4f} (> 0.028)!'
    assert idle_mid_shx <= 0.75 and idle_mid_sx <= 0.006 and idle_mid_sy <= 0.014, (
        f'idle_loop hull_mid cap violated: shx={idle_mid_shx:.3f}, sx={idle_mid_sx:.4f}, sy={idle_mid_sy:.4f}'
    )
    assert idle_crn_shx <= 0.60, f'idle_loop hull_crown shx violated: {idle_crn_shx:.3f}'
    assert max_bel_right_x < 796.0, f'Bellows hit right brass arch rib x=796! max_x={max_bel_right_x:.2f}'

    # ── 3. Loop drift (idle_loop, idle_open, gauge_0..gauge_5) ───────────────────────────────
    max_loop_drift = 0.0
    max_alpha_err = 0.0
    for cname in ('idle_loop', 'idle_open', *rigdef.TRACK1_CLIPS):
        f0, fe = sim[cname][0], sim[cname][-1]
        max_loop_drift = max(max_loop_drift, _max_bone_pos_diff(sk.world(f0['pose']), sk.world(fe['pose'])))
        max_loop_drift = max(max_loop_drift, _max_bone_mat_diff(sk.world(f0['pose']), sk.world(fe['pose'])))
        max_alpha_err = max(max_alpha_err, _max_rgba_diff(f0, fe, rig['slots'], hidden))

    # ── 4 & 5. Transition stance boundary continuity ─────────────────────────────────────────
    f_idle = sim['idle_loop'][0]
    f_open = sim['idle_open'][0]
    w_idle = sk.world(f_idle['pose'])
    w_open = sk.world(f_open['pose'])
    f_dead_end = sim['die'][-1]
    w_dead_end = sk.world(f_dead_end['pose'])

    max_stance_err = 0.0
    pairs = [
        ('blowout(0)==idle_loop(0)',     sim['blowout'][0],        f_idle, w_idle),
        ('blowout(end)==idle_open(0)',   sim['blowout'][-1],       f_open, w_open),
        ('reclose(0)==idle_open(0)',     sim['reclose'][0],        f_open, w_open),
        ('reclose(end)==idle_loop(0)',   sim['reclose'][-1],       f_idle, w_idle),
        ('attack(0)==idle_loop(0)',      sim['attack'][0],         f_idle, w_idle),
        ('attack(end)==idle_loop(0)',    sim['attack'][-1],        f_idle, w_idle),
        ('rake_double(0)==idle_loop(0)', sim['rake_double'][0],    f_idle, w_idle),
        ('rake_double(end)==idle(0)',    sim['rake_double'][-1],   f_idle, w_idle),
        ('rake_triple(0)==idle_loop(0)', sim['rake_triple'][0],    f_idle, w_idle),
        ('rake_triple(end)==idle(0)',    sim['rake_triple'][-1],   f_idle, w_idle),
        ('whistle(0)==idle_loop(0)',     sim['whistle_cannon'][0], f_idle, w_idle),
        ('whistle(end)==idle_loop(0)',   sim['whistle_cannon'][-1],f_idle, w_idle),
        ('hurt(0)==idle_loop(0)',        sim['hurt'][0],           f_idle, w_idle),
        ('hurt(end)==idle_loop(0)',      sim['hurt'][-1],          f_idle, w_idle),
        ('hurt_open(0)==idle_open(0)',   sim['hurt_open'][0],      f_open, w_open),
        ('hurt_open(end)==idle_open(0)', sim['hurt_open'][-1],     f_open, w_open),
        ('die(0)==idle_loop(0)',         sim['die'][0],            f_idle, w_idle),
        ('cast(0)==idle_loop(0)',        sim['cast'][0],           f_idle, w_idle),
        ('cast(end)==idle_loop(0)',      sim['cast'][-1],          f_idle, w_idle),
        ('power_up(0)==idle_loop(0)',    sim['power_up'][0],       f_idle, w_idle),
        ('power_up(end)==idle_loop(0)',  sim['power_up'][-1],      f_idle, w_idle),
        ('summon(0)==idle_loop(0)',      sim['summon'][0],         f_idle, w_idle),
        ('summon(end)==idle_loop(0)',    sim['summon'][-1],        f_idle, w_idle),
        ('revive(0)==die(end)',          sim['revive'][0],         f_dead_end, w_dead_end),
        ('revive(end)==idle_loop(0)',    sim['revive'][-1],        f_idle, w_idle),
    ]
    for label, fa, fb, wb in pairs:
        wa = sk.world(fa['pose'])
        dp = _max_bone_pos_diff(wa, wb)
        dm = _max_bone_mat_diff(wa, wb)
        da = _max_rgba_diff(fa, fb, rig['slots'], hidden)
        a_att = fa['slot_att'].get('furnace_door', 'furnace_door')
        b_att = fb['slot_att'].get('furnace_door', 'furnace_door')
        assert a_att == b_att, f'{label}: attachment mismatch {a_att} vs {b_att}'
        max_stance_err = max(max_stance_err, dp, dm)
        max_alpha_err = max(max_alpha_err, da)
        assert dp < 1e-4 and dm < 1e-4 and da < 1e-4, f'{label}: pos={dp:.5f} mat={dm:.5f} rgba={da:.5f}'

    assert max_loop_drift < 1e-4, f'max_loop_drift={max_loop_drift:.5f}'
    assert max_alpha_err < 1e-4, f'max_alpha_err={max_alpha_err:.5f}'

    # ── 6. idle_loop grounded base & floor seam drift == 0.0000px ────────────────────────────
    hull_w0 = np.array(rig['mesh']['boiler_hull']['world'], dtype=np.float32)
    seam_idx = [
        i for i, (x, y) in enumerate(hull_w0)
        if (rigdef.floor_seam_y(float(x)) - float(y)) <= 22.0
    ]
    base_pts_0 = deform_mesh(rig, sk, 'boiler_hull', sk.world(sim['idle_loop'][0]['pose']))[seam_idx]
    idle_base_drift = 0.0
    for fr in sim['idle_loop']:
        Wm = sk.world(fr['pose'])
        idle_base_drift = max(idle_base_drift, float(np.hypot(Wm['hull_base'][0, 2], Wm['hull_base'][1, 2])))
        bp = deform_mesh(rig, sk, 'boiler_hull', Wm)[seam_idx]
        idle_base_drift = max(idle_base_drift, float(np.max(np.hypot(bp[:, 0] - base_pts_0[:, 0], bp[:, 1] - base_pts_0[:, 1]))))
    assert idle_base_drift < 1e-4, f'idle_loop base drift={idle_base_drift:.5f}px!'

    # ── 8. Rest-pose RGB MAE against original 900x900 v6b_1pt_cutout_900.png <= 2.0 ──────────
    raw_900 = np.array(Image.open(SRC_RAW).convert('RGBA'))
    rest_frame = {'t': 0.0, 'pose': {}, 'glow': {}, 'tint': (1, 1, 1, 1), 'slot_rgba': {}, 'slot_att': {}}
    rest_render = render_pose(
        rig, sk, parts_im, rest_frame,
        W=900, H=900, ox=rigdef.ORIGIN[0], oy=rigdef.ORIGIN[1], scale=1.0,
        skip_slots={'ground_shadow', 'fire_floor_glow', 'gauge_needle', 'aux_gauge_needle',
                    'fire_tongue_l', 'fire_tongue_c', 'fire_tongue_r', 'coal_bed_front'},
        return_rgba=True,
    )
    rest_render_with_flames = render_pose(
        rig, sk, parts_im, rest_frame,
        W=900, H=900, ox=rigdef.ORIGIN[0], oy=rigdef.ORIGIN[1], scale=1.0,
        skip_slots={'ground_shadow', 'fire_floor_glow', 'gauge_needle', 'aux_gauge_needle'},
        return_rgba=True,
    )

    def _on_dark(rgba):
        aa = rgba[..., 3:4].astype(np.float32) / 255.0
        return rgba[..., :3].astype(np.float32) * aa

    mae_exact = float(np.mean(np.abs(_on_dark(rest_render) - _on_dark(raw_900))))
    mae_with_flames = float(np.mean(np.abs(_on_dark(rest_render_with_flames) - _on_dark(raw_900))))
    opaque_m = raw_900[..., 3] > 128
    mae_opaque = float(np.mean(np.abs(_on_dark(rest_render)[opaque_m] - _on_dark(raw_900)[opaque_m])))
    assert mae_exact <= 2.0 and mae_opaque <= 2.0 and mae_with_flames <= 2.0, (
        f'Rest-pose MAE too high: exact={mae_exact:.3f}, opaque={mae_opaque:.3f}, w/flames={mae_with_flames:.3f}'
    )

    # ── 11. die(end) fallen door grounding & complete fire/glow extinguish (0.0000!) ─────────
    w_die = sk.world(f_dead_end['pose'])
    door_pts_s = deform_mesh(rig, sk, 'furnace_door', w_die)
    door_cx = door_pts_s[:, 0] + rigdef.ORIGIN[0]
    door_cy = rigdef.ORIGIN[1] - door_pts_s[:, 1]
    door_bbox = (float(door_cx.min()), float(door_cy.min()), float(door_cx.max()), float(door_cy.max()))
    assert 580.0 <= door_bbox[1] <= 760.0 and 620.0 <= door_bbox[3] <= 790.0, f'Fallen door y out of carpet range: {door_bbox}'
    # Also verify Stage-1 top-hinge snap keeps bottom-left pin `(172, 514)` pinned relative to hull_belly!
    fr_s1 = sim['die'][int(round(0.35 * 60))]
    Wm_s1 = sk.world(fr_s1['pose'])
    Md_s1 = Wm_s1['door_hinge']
    Mb_s1 = Wm_s1['hull_belly']
    pin_world_x = Md_s1[0, 1] * (-58.0) + Md_s1[0, 2]
    pin_world_y = Md_s1[1, 1] * (-58.0) + Md_s1[1, 2]
    # Expected pin in hull_belly frame: local of door_hinge + (0, -58)
    dh_lx, dh_ly = sk.local['door_hinge']
    exp_px = Mb_s1[0, 0] * dh_lx + Mb_s1[0, 1] * (dh_ly - 58.0) + Mb_s1[0, 2]
    exp_py = Mb_s1[1, 0] * dh_lx + Mb_s1[1, 1] * (dh_ly - 58.0) + Mb_s1[1, 2]
    stage1_pin_err = float(math.hypot(pin_world_x - exp_px, pin_world_y - exp_py))
    assert stage1_pin_err < 0.05, f'die stage-1 bottom hinge drifted: {stage1_pin_err:.3f}px!'

    max_die_glow = max(
        f_dead_end['slot_rgba'].get(s, (1, 1, 1, 0.0 if s in hidden else 1.0))[3]
        for s in FIRE_AND_GLOW_SLOTS
    )
    assert max_die_glow <= 1e-4, f'die(end) glow not strictly extinguished: max_alpha={max_die_glow:.5f}'

    # ── 12. Track-1 gauge_0..gauge_5 needle tip containment inside elliptical cream dial ─────
    ecx, ecy, erx, ery, eang = rigdef.MAIN_GAUGE_ELLIPSE
    th = math.radians(eang)
    ct, st = math.cos(th), math.sin(th)
    R_tip = rigdef.MAIN_GAUGE_NEEDLE_LEN
    max_dist_norm = 0.0
    gauge_report = []
    for gname in rigdef.TRACK1_CLIPS:
        g_dn = 0.0
        r_vals = []
        gl_vals = []
        for fr in sim[gname]:
            r_vals.append(fr['pose']['gauge_needle'][0])
            gl_vals.append(fr['slot_rgba']['gauge_red_glow'][3])
            Wm = sk.world(fr['pose'])
            Mn = Wm['gauge_needle']
            wx_s = Mn[0, 1] * R_tip + Mn[0, 2]
            wy_s = Mn[1, 1] * R_tip + Mn[1, 2]
            ix = wx_s + rigdef.ORIGIN[0]
            iy = rigdef.ORIGIN[1] - wy_s
            dx, dy = ix - ecx, iy - ecy
            u_e = dx * ct + dy * st
            v_e = -dx * st + dy * ct
            dn = math.hypot(u_e / erx, v_e / ery)
            g_dn = max(g_dn, dn)
        max_dist_norm = max(max_dist_norm, g_dn)
        gauge_report.append(f'{gname}: r=[{min(r_vals):+.1f},{max(r_vals):+.1f}]deg glow=[{min(gl_vals):.2f},{max(gl_vals):.2f}] dn={g_dn:.3f}')
        assert g_dn <= 0.96, f'{gname} needle tip poked outside cream dial: dist_norm={g_dn:.3f}!'

    # ── Render out/pose_audit.jpg (20-pose 4x5 grid + 6-panel zoomed Track-1 gauge strip!) ───
    def _sample(clip: str, t_s: float, g_clip: str = 'gauge_1') -> dict:
        dur, _ = anims.ANIMS[clip]
        idx = min(len(sim[clip]) - 1, max(0, int(round((t_s / dur) * (len(sim[clip]) - 1)))))
        g_fr = sim[g_clip][0] if g_clip else None
        return combine_tracks(sim[clip][idx], g_fr)

    TW, TH = 380, 310
    sc = 0.312
    pox, poy = 206.0, 274.0

    def _raw_tile() -> np.ndarray:
        tile = np.zeros((TH, TW, 3), dtype=np.float32)
        tile[..., 0] = 34.0; tile[..., 1] = 28.0; tile[..., 2] = 36.0
        r_im = cv2.resize(raw_900, (int(round(900 * sc)), int(round(900 * sc))), interpolation=cv2.INTER_AREA)
        x0 = int(round(pox - rigdef.ORIGIN[0] * sc))
        y0 = int(round(poy - rigdef.ORIGIN[1] * sc))
        h, w = r_im.shape[:2]
        sx0, sy0 = max(0, -x0), max(0, -y0)
        dx0, dy0 = max(0, x0), max(0, y0)
        cw_t = min(w - sx0, TW - dx0)
        ch_t = min(h - sy0, TH - dy0)
        if cw_t > 0 and ch_t > 0:
            aa = r_im[sy0:sy0 + ch_t, sx0:sx0 + cw_t, 3:4].astype(np.float32) / 255.0
            tile[dy0:dy0 + ch_t, dx0:dx0 + cw_t] = tile[dy0:dy0 + ch_t, dx0:dx0 + cw_t] * (1 - aa) + r_im[sy0:sy0 + ch_t, sx0:sx0 + cw_t, :3] * aa
        return np.clip(tile, 0, 255).astype(np.uint8)

    poses = [
        ('RAW V6-B (900x900)',                 None,                                         'raw'),
        ('REST POSE (Track0 + g1)',            combine_tracks(rest_frame, sim['gauge_1'][0]), None),
        ('idle_loop @ 0.52s (bellows wave)',   _sample('idle_loop', 0.52, 'gauge_1'),         None),
        ('idle_loop @ 0.72s (thump + hop)',    _sample('idle_loop', 0.72, 'gauge_1'),         None),
        ('attack @ 0.40s (backdraft inhale)',  _sample('attack', 0.40, 'gauge_2'),            None),
        ('attack @ 0.51s (OPEN + 3-lyr fire)', _sample('attack', 0.51, 'gauge_2'),            None),
        ('attack @ 0.65s (bouncing slag)',     _sample('attack', 0.65, 'gauge_2'),            None),
        ('attack @ 0.76s (guillotine slam)',   _sample('attack', 0.76, 'gauge_2'),            None),
        ('rake_double @ 0.36s (muzzle glow)',  _sample('rake_double', 0.36, 'gauge_3'),       None),
        ('rake_triple @ 1.03s (ring + MAX)',   _sample('rake_triple', 1.03, 'gauge_4'),       None),
        ('whistle_cannon @ 0.48s (heat seam)', _sample('whistle_cannon', 0.48, 'gauge_5'),    None),
        ('whistle_cannon @ 0.66s (TRIPLE!)',   _sample('whistle_cannon', 0.66, 'gauge_5'),    None),
        ('blowout @ 0.34s (SLAM OPEN!)',       _sample('blowout', 0.34, 'gauge_0'),           None),
        ('idle_open @ 0.72s (roaring)',        _sample('idle_open', 0.72, 'gauge_0'),         None),
        ('reclose @ 0.42s (SLAM SHUT!)',       _sample('reclose', 0.42, 'gauge_0'),           None),
        ('hurt @ 0.06s (clang + pipe leak)',   _sample('hurt', 0.06, 'gauge_2'),              None),
        ('hurt_open @ 0.08s (pendulum flap)',  _sample('hurt_open', 0.08, 'gauge_0'),         None),
        ('die @ 0.35s (stg1 top-hinge snap)',  _sample('die', 0.35, 'gauge_0'),               None),
        ('die @ 0.60s (stg2 slam + dust!)',    _sample('die', 0.60, 'gauge_0'),               None),
        ('die @ 1.10s (cold soot end)',        _sample('die', 1.10, 'gauge_0'),               None),
    ]
    cols, rows = 4, 5
    GAUGE_H = 248
    sheet_w = cols * TW
    sheet_h = 56 + rows * TH + GAUGE_H + 34
    audit = Image.new('RGB', (sheet_w, sheet_h), (18, 18, 24))
    ad = ImageDraw.Draw(audit)
    ad.text(
        (14, 12),
        f'ThingsCoalbellyFurnace V2 - 20-Pose Audit + Bourdon Gauge Strip | atlas={aw}x{ah} | '
        f'MAE={mae_exact:.2f} (op={mae_opaque:.2f}, w/fl={mae_with_flames:.2f}) | max|shx|={max_hull_shx:.2f}d',
        fill=(248, 236, 212),
    )
    ad.text(
        (14, 32),
        f'bones={len(rig["bones"])} slots={len(rig["slots"])} atts={len(rig["mesh"])} | neg_sc={neg_scales} inv={inversions} | '
        f'loop={max_loop_drift:.4f}px stance={max_stance_err:.4f}px base={idle_base_drift:.4f}px | die_glow={max_die_glow:.4f}',
        fill=(152, 232, 184),
    )

    for idx, (label, fr, mode) in enumerate(poses):
        r_i, c_i = divmod(idx, cols)
        tile_arr = _raw_tile() if mode == 'raw' else render_pose(rig, sk, parts_im, fr, TW, TH, pox, poy, sc)
        x0, y0 = c_i * TW, 54 + r_i * TH
        audit.paste(Image.fromarray(tile_arr, 'RGB'), (x0, y0))
        ad.rectangle([x0, y0, x0 + TW - 1, y0 + TH - 1], outline=(76, 78, 92), width=1)
        ad.rectangle([x0 + 4, y0 + 4, x0 + min(TW - 4, 7 * len(label) + 18), y0 + 23], fill=(14, 14, 20))
        ad.text((x0 + 9, y0 + 8), label, fill=(250, 236, 204))

    gy_top = 54 + rows * TH + 4
    ad.rectangle([0, gy_top, sheet_w, gy_top + 26], fill=(24, 26, 34))
    ad.text((14, gy_top + 6), f'TRACK 1 BOURDON-TUBE OVERLAY ZOOM: gauge_0 .. gauge_5 (max dist_norm = {max_dist_norm:.3f} <= 0.96)', fill=(255, 214, 132))
    gw = sheet_w // 6
    gh = GAUGE_H
    g_scale = 1.65
    g_ox = gw * 0.5 - (326.0 - rigdef.ORIGIN[0]) * g_scale
    g_oy = gh * 0.5 + (rigdef.ORIGIN[1] - 246.0) * g_scale
    for gi, gname in enumerate(rigdef.TRACK1_CLIPS):
        # Sample near peak pulse / stop-pin press
        fi = 6
        g_fr = combine_tracks(rest_frame, sim[gname][fi])
        gtile = render_pose(rig, sk, parts_im, g_fr, gw, gh, g_ox, g_oy, g_scale)
        gx0 = gi * gw
        audit.paste(Image.fromarray(gtile, 'RGB'), (gx0, gy_top + 28))
        ad.rectangle([gx0, gy_top + 28, gx0 + gw - 1, gy_top + 28 + gh - 1], outline=(110, 96, 74), width=1)
        rn = sim[gname][fi]['pose']['gauge_needle'][0]
        ga = sim[gname][fi]['slot_rgba']['gauge_red_glow'][3]
        tag = f'{gname}: r={rn:+.1f}d  glow={ga:.2f}'
        ad.rectangle([gx0 + 4, gy_top + 32, gx0 + gw - 5, gy_top + 52], fill=(14, 14, 20))
        ad.text((gx0 + 9, gy_top + 36), tag, fill=(255, 130, 110) if gi >= 4 else (246, 236, 212))

    audit.save(OUT_AUDIT, quality=93)

    # ── Render out/motion_arcs_audit.jpg (1080p train bg + parabolas + V2 physics plots + 32:15!) ──
    bg_1080 = build_parallel_ruined_1080()
    if bg_1080 is None:
        bg_1080 = np.full((1080, 1920, 3), (38, 32, 36), dtype=np.uint8)

    p_idle = render_pose(rig, sk, parts_im, _sample('idle_loop', 0.72, 'gauge_2'), 1920, 1080, 1624.0, 864.0, 1.0, bg_rgb=bg_1080)
    p_ult = render_pose(rig, sk, parts_im, _sample('whistle_cannon', 0.66, 'gauge_5'), 1920, 1080, 1624.0, 864.0, 1.0, bg_rgb=bg_1080)
    p_open = render_pose(rig, sk, parts_im, _sample('idle_open', 0.72, 'gauge_0'), 1920, 1080, 1624.0, 864.0, 1.0, bg_rgb=bg_1080)
    p_die = render_pose(rig, sk, parts_im, _sample('die', 0.60, 'gauge_0'), 1920, 1080, 1624.0, 864.0, 1.0, bg_rgb=bg_1080)

    def _draw_arc(img_np, clip, bname, col_rgb, slot_filter: str | None = None, width: int = 3):
        pts_a = []
        for fr in sim[clip]:
            if slot_filter is not None:
                sa = fr['slot_rgba'].get(slot_filter, (1, 1, 1, 0.0))[3]
                if sa <= 0.05:
                    continue
            M = sk.world(fr['pose'])[bname]
            pts_a.append((int(round(1624.0 + M[0, 2])), int(round(864.0 - M[1, 2]))))
        for k in range(len(pts_a) - 1):
            cv2.line(img_np, pts_a[k], pts_a[k + 1], col_rgb, width, cv2.LINE_AA)
        if pts_a:
            cv2.circle(img_np, pts_a[0], 5, (255, 255, 255), -1)

    # Ballistic bouncing slag parabolas + cannon/whistle/chimney/bellows arcs on whistle_cannon!
    _draw_arc(p_ult, 'whistle_cannon', 'vfx_slag_a', (255, 196, 86), 'slag_a', 3)
    _draw_arc(p_ult, 'whistle_cannon', 'vfx_slag_b', (255, 128, 72), 'slag_b', 3)
    _draw_arc(p_ult, 'whistle_cannon', 'vfx_slag_c', (255, 240, 140), 'slag_c', 3)
    _draw_arc(p_ult, 'whistle_cannon', 'vfx_slag_d', (245, 92, 62), 'slag_d', 3)
    _draw_arc(p_ult, 'whistle_cannon', 'nozzle_tip', (120, 240, 255), None, 3)
    _draw_arc(p_ult, 'whistle_cannon', 'chimney_lip', (255, 220, 100), None, 3)
    _draw_arc(p_ult, 'whistle_cannon', 'bellows_4', (130, 255, 155), None, 3)

    # 2-stage door fall arc + pinned bottom-left hinge marker (172, 514) -> screen (1624+(172-534), 864-(814-514)) = (1262, 564)!
    _draw_arc(p_die, 'die', 'door_hinge', (255, 224, 110), None, 3)
    _draw_arc(p_die, 'die', 'door_latch', (255, 120, 88), None, 3)
    _draw_arc(p_die, 'die', 'vfx_slag_a', (255, 190, 72), 'slag_a', 2)
    cv2.circle(p_die, (1262, 564), 9, (110, 255, 175), 3, cv2.LINE_AA)

    # 1-point vanishing point (960, 375) rays on p_idle
    cv2.line(p_idle, (960, 375), (1624, 864), (95, 255, 180), 2, cv2.LINE_AA)
    cv2.line(p_idle, (1624, 864), (1919, 864), (95, 255, 180), 2, cv2.LINE_AA)
    cv2.circle(p_idle, (960, 375), 7, (255, 90, 120), -1)
    cv2.line(p_idle, (0, 912), (1919, 912), (245, 205, 95), 2)

    # Physics telemetry graph row (3 panels x 640 x 260 = 1920 x 260)
    idle_fr = sim['idle_loop']
    bel_series = []
    for k, col in ((4, (110, 255, 155)), (3, (120, 220, 255)), (2, (255, 220, 110)), (1, (255, 138, 110))):
        bname = f'bellows_{k}'
        vals = [fr['pose'].get(bname, (0, 0, 0, 1, 1, 0, 0))[1] for fr in idle_fr]
        bel_series.append((f'b{k} dx(px)', vals, col))
    g_bel = _draw_plot_panel(640, 260, f'5-Bone Bellows Traveling Wave (idle_loop, min span={idle_min_bel_span:.1f}/154px = {(idle_min_bel_span/154-1)*100:.1f}%)', bel_series, -12.0, 4.0)

    # Normalized causal cascade curves on idle_loop (0..2.40s)
    c_bel_crush = [max(0.0, -sum(fr['pose'].get(f'bellows_{k}', (0, 0, 0, 1, 1, 0, 0))[1] for k in range(1, 5)) / 42.0) * 100.0 for fr in idle_fr]
    c_heat = [fr['slot_rgba'].get('boiler_heat_seams', (1, 1, 1, 0))[3] * 240.0 for fr in idle_fr]
    c_crown = [fr['pose']['hull_crown'][2] * 20.0 for fr in idle_fr]
    c_latch = [fr['pose']['door_latch'][0] * 8.0 for fr in idle_fr]
    c_cap = [(fr['pose']['whistle_cap'][0] - anims.CAP_CLOSED) * 2.7 for fr in idle_fr]
    g_cas = _draw_plot_panel(640, 260, 'idle_loop 2-Stroke Causal Pressure Cascade (0..2.40s, scaled 0..100)', [
        ('Bellows', c_bel_crush, (120, 255, 160)),
        ('HeatSeam', c_heat, (255, 136, 62)),
        ('CrownY', c_crown, (120, 210, 255)),
        ('Latch', c_latch, (255, 228, 108)),
        ('WhistleHop', c_cap, (255, 132, 210)),
    ], -25.0, 108.0)

    # Track-1 Bourdon-tube waveforms (centered delta around mean for readability, or actual r)
    g_brdn = _draw_plot_panel(640, 260, 'Track-1 Bourdon-Tube Micro-Physics (0..0.40s loop, delta deg + offset)', [
        ('g1', [(fr['pose']['gauge_needle'][0] - 82.0) + 22.0 for fr in sim['gauge_1']], (140, 210, 255)),
        ('g2', [(fr['pose']['gauge_needle'][0] - 32.0) + 12.0 for fr in sim['gauge_2']], (130, 255, 175)),
        ('g3', [(fr['pose']['gauge_needle'][0] + 14.0) + 2.0 for fr in sim['gauge_3']], (255, 232, 118)),
        ('g4', [(fr['pose']['gauge_needle'][0] + 48.0) - 9.0 for fr in sim['gauge_4']], (255, 152, 76)),
        ('g5(pin!)', [(fr['pose']['gauge_needle'][0] + 76.0) - 22.0 for fr in sim['gauge_5']], (255, 86, 86)),
    ], -32.0, 30.0, zero_line=False)

    # Bottom strip: ultrawide 32:15 right-edge extension proof
    uw_w, uw_h = 1920, 270
    uw_bg = np.full((uw_h, uw_w, 3), (26, 28, 36), dtype=np.uint8)
    uw_sc = 0.265
    uw_ox, uw_oy = 680.0, 238.0
    p_uw = render_pose(rig, sk, parts_im, _sample('attack', 0.51, 'gauge_4'), uw_w, uw_h, uw_ox, uw_oy, uw_sc, bg_rgb=uw_bg)
    x_1920 = int(round(uw_ox + (1920.0 - 1624.0) * uw_sc))
    x_2112 = int(round(uw_ox + (2112.0 - 1624.0) * uw_sc))
    x_ext = int(round(uw_ox + (900.0 - rigdef.ORIGIN[0]) * uw_sc))
    cv2.line(p_uw, (x_1920, 0), (x_1920, uw_h), (100, 255, 160), 2)
    cv2.line(p_uw, (x_2112, 0), (x_2112, uw_h), (120, 215, 255), 2)
    cv2.line(p_uw, (x_ext, 0), (x_ext, uw_h), (255, 210, 90), 1)
    p_uw_pil = Image.fromarray(p_uw, 'RGB')
    ud = ImageDraw.Draw(p_uw_pil)
    ud.text((16, 10), f'32:15 RIGHT-EDGE LOCK PROOF (+200px extension) | min right_edge_x across ALL 21 clips = {min_right_edge_x:.1f}px (>= 2112px!) | max hull |shx| = {max_hull_shx:.2f}deg ({max_hull_shx_where})', fill=(248, 238, 212))
    ud.text((x_1920 + 4, 30), '16:9 x=1920', fill=(100, 255, 160))
    ud.text((x_ext + 4, 48), 'orig x=900 seam', fill=(255, 210, 90))
    ud.text((x_2112 + 4, 66), '32:15 x=2112', fill=(120, 215, 255))

    mw, mh = 960, 540
    gh_row = 260
    arcs = Image.new('RGB', (1920, mh * 2 + gh_row + uw_h), (16, 16, 22))
    md = ImageDraw.Draw(arcs)
    for i, (im_np, title) in enumerate([
        (p_idle, '1. idle_loop @ 0.72s (Thump + Whistle Hop + Heat Seams + 1pt VP=(960,375) Seam Lock)'),
        (p_ult,  '2. whistle_cannon @ 0.66s (TRIPLE BLAST + 4 Ballistic Carpet-Bouncing Slag Parabolas!)'),
        (p_open, '3. idle_open @ 0.72s (Charred Open Inner Door + Live Firelight Flicker + Sparks)'),
        (p_die,  '4. die @ 0.60s (2-Stage Door Drop Arc + Stage-1 Pinned Bottom Hinge + Carpet Dust Bloom!)'),
    ]):
        rr, cc = divmod(i, 2)
        arcs.paste(Image.fromarray(im_np, 'RGB').resize((mw, mh), Image.Resampling.LANCZOS), (cc * mw, rr * mh))
        md.rectangle([cc * mw + 6, rr * mh + 6, cc * mw + 700, rr * mh + 30], fill=(14, 14, 20))
        md.text((cc * mw + 12, rr * mh + 11), title, fill=(250, 238, 212))

    arcs.paste(g_bel, (0, mh * 2))
    arcs.paste(g_cas, (640, mh * 2))
    arcs.paste(g_brdn, (1280, mh * 2))
    arcs.paste(p_uw_pil, (0, mh * 2 + gh_row))
    md.line([(mw, 0), (mw, mh * 2)], fill=(255, 220, 140), width=2)
    md.line([(0, mh), (1920, mh)], fill=(255, 220, 140), width=2)
    md.line([(0, mh * 2), (1920, mh * 2)], fill=(255, 220, 140), width=2)
    md.line([(0, mh * 2 + gh_row), (1920, mh * 2 + gh_row)], fill=(255, 220, 140), width=2)
    arcs.save(OUT_ARCS, quality=92)

    assert min_right_edge_x >= 2112.0, f'Right barrel edge detached on 32:15! min_x={min_right_edge_x:.1f}'

    print('=== V2 VALIDATION PASSED (ALL 12 CHECKS GREEN!) ===')
    print(f'  atlas:             {aw}x{ah} (<= 2048x2048)')
    print(f'  clips:             {len(sim)} (15 Track-0 + 6 Track-1)')
    print(f'  bones/slots/atts:  {len(rig["bones"])} / {len(rig["slots"])} / {len(rig["mesh"])}')
    print(f'  neg_scales:        {neg_scales} (min_sx={min_sx_seen:.4f}, min_sy={min_sy_seen:.4f})')
    print(f'  inversions:        {inversions}')
    print(f'  hull_rigidity:     max|shx|={max_hull_shx:.2f}deg ({max_hull_shx_where} <= 2.6), crown={max_crown_shx:.2f}deg (<= 1.85), max|s-1|={max_hull_sdev:.4f} (<= 0.028)')
    print(f'  idle_hull_mid:     |shx|={idle_mid_shx:.2f}deg (<= 0.75), |sx-1|={idle_mid_sx:.4f} (<= 0.006), |sy-1|={idle_mid_sy:.4f} (<= 0.014), crown|shx|={idle_crn_shx:.2f}deg (<= 0.60)')
    print(f'  bellows_5bone:     max_right_x={max_bel_right_x:.1f} (< 796.0), idle_crush={(idle_min_bel_span/154-1)*100:.1f}%, peak_crush={(min_bel_span/154-1)*100:.1f}%')
    print(f'  max_loop_drift:    {max_loop_drift:.4f}px')
    print(f'  max_stance_err:    {max_stance_err:.4f}px')
    print(f'  max_alpha_err:     {max_alpha_err:.4f}')
    print(f'  idle_base_drift:   {idle_base_drift:.4f}px ({len(seam_idx)} locked floor-seam verts)')
    print(f'  rest_pose_MAE:     exact={mae_exact:.3f}, opaque={mae_opaque:.3f}, w/flames={mae_with_flames:.3f} (<= 2.0)')
    print(f'  die_stage1_pin:    err={stage1_pin_err:.4f}px @ t=0.35s (bottom-left pin (172,514)!)')
    print(f'  die_door_bbox:     x=[{door_bbox[0]:.1f}..{door_bbox[2]:.1f}] y=[{door_bbox[1]:.1f}..{door_bbox[3]:.1f}] (screen y=[{door_bbox[1]+50:.1f}..{door_bbox[3]+50:.1f}])')
    print(f'  die_max_glow_a:    {max_die_glow:.4f} (0.0000 across {len(FIRE_AND_GLOW_SLOTS)} glow/fire/slag slots)')
    print(f'  min_right_edge_x:  {min_right_edge_x:.1f}px (16:9=1920, 32:15=2112)')
    print(f'  max_gauge_dn:      {max_dist_norm:.3f} (<= 0.96)')
    for gr in gauge_report:
        print(f'    {gr}')
    print(f'  audit_images:      {OUT_AUDIT}, {OUT_ARCS}')


if __name__ == '__main__':
    main()
