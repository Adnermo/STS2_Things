"""60Hz Mesh-Deformed Motion Validator, Cross-Carriage Aerial Snatch Auditor,
`beak_card` Alignment & Jaw Clamp Auditor, Wrist Zero-Crack Auditor, VFX Alpha Ceiling Auditor,
Floor-Clearance Auditor & 20-Pose Master Contact Sheet Generator
for ThingsSootSeagull (煤烟海鸥 — V2 Master Pass)."""
from __future__ import annotations

import json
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
from rigkit import load_rig, simulate  # noqa: E402

SPJSON = ROOT / 'STS2_Things/animations/monsters/soot_seagull/soot_seagull.spjson'
SCRATCH_OUT = HERE / 'scratch' / 'soot_seagull_rig_sheet.png'
SCRATCH_OUT.parent.mkdir(parents=True, exist_ok=True)


def deform_mesh(rig, sk, slot_name: str, Wm: dict):
    m = rig['mesh'][slot_name]
    ox0, oy0 = rigdef.ORIGIN
    pts = []
    for p, wl in zip(m['world'], m['wts']):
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
        pts.append((wx, wy))
    return np.array(pts, dtype=np.float32)


def _eval_spjson_pose(anim_data: dict, t: float) -> dict:
    pose = {}
    for bname, tl in anim_data.get('bones', {}).items():
        r = dx = dy = shx = shy = 0.0
        sx = sy = 1.0

        def _interp1(arr, field, default):
            if not arr:
                return default
            t0 = arr[0].get('time', 0.0)
            if t <= t0:
                return float(arr[0].get(field, default))
            for i in range(len(arr) - 1):
                ta = arr[i].get('time', 0.0)
                tb = arr[i + 1].get('time', 0.0)
                if t <= tb:
                    u = (t - ta) / max(tb - ta, 1e-9)
                    va = float(arr[i].get(field, default))
                    vb = float(arr[i + 1].get(field, default))
                    return va + (vb - va) * u
            return float(arr[-1].get(field, default))

        if 'rotate' in tl:
            r = _interp1(tl['rotate'], 'value', 0.0)
        if 'translate' in tl:
            dx = _interp1(tl['translate'], 'x', 0.0)
            dy = _interp1(tl['translate'], 'y', 0.0)
        if 'scale' in tl:
            sx = _interp1(tl['scale'], 'x', 1.0)
            sy = _interp1(tl['scale'], 'y', 1.0)
        if 'shear' in tl:
            shx = _interp1(tl['shear'], 'x', 0.0)
            shy = _interp1(tl['shear'], 'y', 0.0)
        pose[bname] = (r, dx, dy, sx, sy, shx, shy)
    return pose


def _draw_mock_card_on_canvas(canvas: np.ndarray, M_card: np.ndarray, ox: float, oy: float, scale: float) -> None:
    """Draw a crisp miniature STS2 stolen card rectangle gripped right on `beak_card`!
    Card top edge passes right through local `(0, 0)` of `beak_card` so the beak visibly pinches it!"""
    local_corners = np.array([
        [-72.0, +18.0, 1.0],
        [+52.0, +18.0, 1.0],
        [+52.0, -148.0, 1.0],
        [-72.0, -148.0, 1.0],
    ], dtype=np.float64)
    inner_art = np.array([
        [-58.0, -4.0, 1.0],
        [+38.0, -4.0, 1.0],
        [+38.0, -76.0, 1.0],
        [-58.0, -76.0, 1.0],
    ], dtype=np.float64)

    def to_px(pts_local):
        w = (M_card @ pts_local.T).T
        px = np.stack([ox + w[:, 0] * scale, oy - w[:, 1] * scale], axis=1)
        return np.int32(np.round(px))

    outer_px = to_px(local_corners)
    inner_px = to_px(inner_art)
    H, W = canvas.shape[:2]
    ov = np.zeros((H, W, 4), dtype=np.uint8)
    cv2.fillConvexPoly(ov, outer_px, (52, 62, 86, 245))
    cv2.fillConvexPoly(ov, inner_px, (158, 92, 64, 245))
    cv2.polylines(ov, [outer_px], True, (236, 206, 132, 255), 2, cv2.LINE_AA)
    bc_px = to_px(np.array([[0.0, 0.0, 1.0]]))[0]
    cv2.circle(ov, (int(bc_px[0]), int(bc_px[1])), 3, (255, 86, 86, 255), -1, cv2.LINE_AA)

    a = ov[..., 3:4].astype(np.float32) / 255.0
    canvas[..., :3] = canvas[..., :3] * (1.0 - a) + ov[..., :3].astype(np.float32) * a


def render_pose(
    rig,
    sk,
    parts_im,
    frame,
    W=500,
    H=380,
    ox=265,
    oy=342,
    scale=0.245,
    show_card: bool = False,
    flip_x: bool = False,
):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 24.0
    canvas[..., 1] = 28.0
    canvas[..., 2] = 38.0
    canvas[..., 3] = 255.0
    cv2.line(canvas, (0, oy), (W, oy), (96, 102, 120, 255), 1)

    Wm = sk.world(frame['pose'])
    gt = frame['tint'] if len(frame['tint']) == 4 else tuple(frame['tint']) + (1.0,)

    for sl in rig['slots']:
        n = sl['name']
        if show_card and n == 'head':
            _draw_mock_card_on_canvas(canvas, Wm['beak_card'], ox, oy, scale)

        ov = frame['slot_rgba'].get(n, (1.0, 1.0, 1.0, 0.0 if n in rigdef.HIDDEN_AT_REST else 1.0))
        col = (gt[0] * ov[0], gt[1] * ov[1], gt[2] * ov[2], gt[3] * ov[3])
        if col[3] <= 0.01:
            continue

        m = rig['mesh'][n]
        im = parts_im[n]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, n, Wm)
        dst_xy = np.stack([ox + dst_world[:, 0] * scale, oy - dst_world[:, 1] * scale], axis=1)

        tris = m['tris']
        layer = np.zeros((H, W, 4), dtype=np.float32)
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
            patch = im[sy0:sy1, sx0:sx1]
            M = cv2.getAffineTransform(r_src, r_dst)
            warped = cv2.warpAffine(patch, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
            mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
            cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
            m_on = mask > 0
            sub = layer[y0:y1, x0:x1]
            sub[m_on] = np.maximum(sub[m_on], warped[m_on].astype(np.float32))

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive' or n in rigdef.ADDITIVE_SLOTS:
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    out = np.clip(canvas[..., :3], 0, 255).astype(np.uint8)
    if flip_x:
        out = out[:, ::-1, :].copy()
    return out


def main() -> None:
    rig, sk = load_rig()
    sp = json.loads(SPJSON.read_text('utf-8'))
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in rigdef.ORDER}

    # Verify mandatory `beak_card` & `tag_1` setup hierarchy in packaged .spjson!
    sp_bones = {b['name']: b for b in sp['bones']}
    assert 'beak_card' in sp_bones, 'MISSING mandatory beak_card bone in .spjson!'
    assert sp_bones['beak_card'].get('parent') == 'head', f'beak_card parent mismatch: {sp_bones["beak_card"]}'
    assert 'tag_1' in sp_bones and sp_bones['tag_1'].get('parent') == 'leg_r', 'tag_1 must be child of leg_r!'

    expected_clips = [
        'idle_loop', 'holding_idle_loop', 'swoop_dive', 'snatch', 'fly_back',
        'attack', 'cast', 'drop', 'hurt', 'power_up', 'die', 'summon', 'revive',
    ]
    assert list(sp['animations'].keys()) == expected_clips, (
        f'Clip list mismatch: got {list(sp["animations"].keys())}, expected {expected_clips}'
    )

    W_rest = sk.world({})
    beak_setup_world = W_rest['beak_card'][:2, 2].copy()
    beak_setup_local = sk.local['beak_card']
    JAW_TIP_LOCAL = np.array([-144.0, -52.0, 1.0])

    skip_inv = {'ground_shadow', 'soot_puff_1', 'soot_puff_2', 'feather_1', 'feather_2', 'feather_3', 'swoop_smear'}
    rest_areas = {}
    for sname in rigdef.ORDER:
        if sname in skip_inv:
            continue
        m = rig['mesh'][sname]
        rpts = deform_mesh(rig, sk, sname, W_rest)
        tris = m['tris']
        areas = []
        for k in range(0, len(tris), 3):
            p0, p1, p2 = rpts[tris[k]], rpts[tris[k + 1]], rpts[tris[k + 2]]
            areas.append((p1[0] - p0[0]) * (p2[1] - p0[1]) - (p2[0] - p0[0]) * (p1[1] - p0[1]))
        rest_areas[sname] = areas

    neg_scales = 0
    inversions = 0
    inv_details: list[str] = []
    loop_errs: dict[str, tuple[float, float]] = {}
    max_soot_alpha = 0.0
    max_smear_alpha = 0.0
    beak_card_spjson_max_err = 0.0
    beak_card_head_dist_err = 0.0

    holding_jaw_min, holding_jaw_max = 999.0, -999.0
    holding_pinch_dist_max = 0.0
    swoop_jaw_max = -999.0
    swoop_torso_max = -999.0
    swoop_leg_max = -999.0
    swoop_shadow_start, swoop_shadow_min = -1.0, 999.0
    snatch_hit_jaw = 0.0
    snatch_end_jaw = 0.0
    snatch_shadow_max = -1.0
    flyback_jaw_min, flyback_jaw_max = 999.0, -999.0
    flyback_card_min, flyback_card_max = 999.0, -999.0
    flyback_shadow_mid, flyback_shadow_end = 999.0, -1.0
    drop_jaw_max = -999.0
    drop_head_min = 999.0
    wr_near_min, wr_near_max = 999.0, -999.0
    wr_far_min, wr_far_max = 999.0, -999.0
    die_final_min_y = 9999.0
    die_part_mins: dict[str, float] = {}
    tag_rot_min, tag_rot_max = 999.0, -999.0

    sim_cache: dict[str, list[dict]] = {}
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        sim_cache[cname] = frames
        anim_sp = sp['animations'][cname]

        for fi, fr in enumerate(frames):
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1

            for sb in ('soot_puff_1', 'soot_puff_2'):
                if sb in fr['slot_rgba']:
                    max_soot_alpha = max(max_soot_alpha, float(fr['slot_rgba'][sb][3]))
            if 'swoop_smear' in fr['slot_rgba']:
                max_smear_alpha = max(max_smear_alpha, float(fr['slot_rgba']['swoop_smear'][3]))

            if 'tag_1' in fr['pose']:
                tr = float(fr['pose']['tag_1'][0])
                tag_rot_min = min(tag_rot_min, tr)
                tag_rot_max = max(tag_rot_max, tr)

            wn = float(fr['pose'].get('wing_near_out', (0.0,))[0])
            wf = float(fr['pose'].get('wing_far_out', (0.0,))[0])
            wr_near_min, wr_near_max = min(wr_near_min, wn), max(wr_near_max, wn)
            wr_far_min, wr_far_max = min(wr_far_min, wf), max(wr_far_max, wf)

            Wm = sk.world(fr['pose'])
            Wm_sp = sk.world(_eval_spjson_pose(anim_sp, fr['t']))

            bc_sim = Wm['beak_card'][:2, 2]
            bc_sp = Wm_sp['beak_card'][:2, 2]
            beak_card_spjson_max_err = max(beak_card_spjson_max_err, float(np.linalg.norm(bc_sim - bc_sp)))
            bc_in_head = (np.linalg.inv(Wm['head']) @ np.array([bc_sim[0], bc_sim[1], 1.0]))[:2]
            beak_card_head_dist_err = max(
                beak_card_head_dist_err,
                float(np.linalg.norm(bc_in_head - np.array(beak_setup_local))),
            )

            jr = float(fr['pose'].get('jaw_lower', (0.0,))[0])
            sh_a = float(fr['slot_rgba'].get('ground_shadow', (1.0, 1.0, 1.0, 1.0))[3])

            if cname == 'holding_idle_loop':
                holding_jaw_min = min(holding_jaw_min, jr)
                holding_jaw_max = max(holding_jaw_max, jr)
                jaw_tip_w = (Wm['jaw_lower'] @ JAW_TIP_LOCAL)[:2]
                holding_pinch_dist_max = max(holding_pinch_dist_max, float(np.linalg.norm(jaw_tip_w - bc_sim)))

            elif cname == 'swoop_dive':
                swoop_jaw_max = max(swoop_jaw_max, jr)
                swoop_torso_max = max(swoop_torso_max, float(fr['pose'].get('torso', (0.0,))[0]))
                swoop_leg_max = max(swoop_leg_max, float(fr['pose'].get('leg_l', (0.0,))[0]))
                if fi == 0:
                    swoop_shadow_start = sh_a
                swoop_shadow_min = min(swoop_shadow_min, sh_a)

            elif cname == 'snatch':
                if abs(fr['t'] - 0.16) < 0.01:
                    snatch_hit_jaw = jr
                if fi == len(frames) - 1:
                    snatch_end_jaw = jr
                snatch_shadow_max = max(snatch_shadow_max, sh_a)

            elif cname == 'fly_back':
                flyback_jaw_min = min(flyback_jaw_min, jr)
                flyback_jaw_max = max(flyback_jaw_max, jr)
                if fr['t'] <= 0.48:
                    cr = float(fr['pose'].get('beak_card', (0.0,))[0])
                    flyback_card_min = min(flyback_card_min, cr)
                    flyback_card_max = max(flyback_card_max, cr)
                if abs(fr['t'] - 0.24) < 0.015:
                    flyback_shadow_mid = min(flyback_shadow_mid, sh_a)
                if fi == len(frames) - 1:
                    flyback_shadow_end = sh_a

            elif cname == 'drop':
                drop_jaw_max = max(drop_jaw_max, jr)
                drop_head_min = min(drop_head_min, float(fr['pose'].get('head', (0.0,))[0]))

            for sname, r_areas in rest_areas.items():
                m = rig['mesh'][sname]
                pts = deform_mesh(rig, sk, sname, Wm)
                tris = m['tris']
                for ti, k in enumerate(range(0, len(tris), 3)):
                    p0, p1, p2 = pts[tris[k]], pts[tris[k + 1]], pts[tris[k + 2]]
                    area = (p1[0] - p0[0]) * (p2[1] - p0[1]) - (p2[0] - p0[0]) * (p1[1] - p0[1])
                    if r_areas[ti] * area < -1e-2:
                        inversions += 1
                        if len(inv_details) < 16:
                            inv_details.append(f'{cname}@{fr["t"]:.3f}s:{sname}[tri={ti}]')

            if cname == 'die' and fi == len(frames) - 1:
                for sname in (
                    'torso', 'neck', 'head', 'jaw_lower', 'tail',
                    'wing_near_in', 'wing_near_out', 'wing_far_in', 'wing_far_out',
                    'leg_l', 'leg_r', 'tag_1',
                ):
                    pts = deform_mesh(rig, sk, sname, Wm)
                    mn = float(pts[:, 1].min())
                    die_part_mins[sname] = round(mn, 1)
                    die_final_min_y = min(die_final_min_y, mn)

        if loop:
            W0 = sk.world(frames[0]['pose'])
            W1 = sk.world(frames[-1]['pose'])
            pos_e = rot_e = 0.0
            for b in sk.idx:
                pos_e = max(pos_e, float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2])))
                rot_e = max(rot_e, float(np.linalg.norm(W0[b][:2, :2] - W1[b][:2, :2])))
            loop_errs[cname] = (pos_e, rot_e)

    loop_max_err = max(v[0] for v in loop_errs.values())
    loop_rot_err = max(v[1] for v in loop_errs.values())
    clip_durations = {name: dur for name, dur, _ in anims.CLIPS}

    print('60Hz Validation Summary (ThingsSootSeagull — V2 Master Pass):')
    print(f'  packaged_bones             = {len(sp["bones"])}')
    print(f'  packaged_slots             = {len(sp["slots"])}')
    print(f'  packaged_clips ({len(sp["animations"])})        = {list(sp["animations"].keys())}')
    print(f'  clip_durations_s           = {clip_durations}')
    print(f'  packaged_events            = { {k: v.get("events") for k, v in sp["animations"].items() if "events" in v} }')
    print(f'  negative_scales            = {neg_scales}')
    print(f'  mesh_inversions            = {inversions}')
    if inv_details:
        print(f'  inversion_samples          = {inv_details}')
    print(f'  loop_drift_by_clip         = { {k: (round(v[0], 4), round(v[1], 6)) for k, v in loop_errs.items()} }')
    print(f'  loop_max_err_px            = {loop_max_err:.4f} (rot_mat_err={loop_rot_err:.6f})')
    print(f'  beak_card_setup_local      = ({beak_setup_local[0]:.2f}, {beak_setup_local[1]:.2f}) parent=head')
    print(f'  beak_card_setup_world      = ({beak_setup_world[0]:.2f}, {beak_setup_world[1]:.2f}) [master={rigdef.BEAK_CARD_POS}]')
    print(f'  beak_card_spjson_err_px    = {beak_card_spjson_max_err:.4f} (< 0.50; head_dist_err={beak_card_head_dist_err:.4f}px)')
    print(f'  wing_near_out_range_deg    = [{wr_near_min:+.2f} .. {wr_near_max:+.2f}] (zero-crack: [-46 .. +15])')
    print(f'  wing_far_out_range_deg     = [{wr_far_min:+.2f} .. {wr_far_max:+.2f}] (zero-crack: [-38 .. +24])')
    print(f'  holding_jaw_clamp_deg      = [{holding_jaw_min:+.2f} .. {holding_jaw_max:+.2f}] (tip_to_card_max={holding_pinch_dist_max:.1f}px)')
    print(f'  swoop_dive_audit           = jaw_max={swoop_jaw_max:+.2f}, torso_max={swoop_torso_max:+.2f}, leg_max={swoop_leg_max:+.2f}, shadow={swoop_shadow_start:.2f}->{swoop_shadow_min:.2f}')
    print(f'  snatch_audit               = hit@0.16s:{snatch_hit_jaw:+.2f}, end@0.42s:{snatch_end_jaw:+.2f}, shadow_max={snatch_shadow_max:.2f}')
    print(f'  fly_back_audit             = jaw=[{flyback_jaw_min:+.2f}..{flyback_jaw_max:+.2f}], card=[{flyback_card_min:+.2f}..{flyback_card_max:+.2f}], shadow_mid={flyback_shadow_mid:.2f}->end={flyback_shadow_end:.2f}')
    print(f'  drop_audit                 = jaw_max={drop_jaw_max:+.2f}, head_min={drop_head_min:+.2f}')
    print(f'  tag_1_240hz_swing_deg      = [{tag_rot_min:+.2f} .. {tag_rot_max:+.2f}]')
    print(f'  max_soot_alpha             = {max_soot_alpha:.4f} (<= 0.541)')
    print(f'  max_smear_alpha            = {max_smear_alpha:.4f} (<= 0.601)')
    print(f'  die_final_min_y            = {die_final_min_y:.2f} (parts={die_part_mins})')

    # 20-Pose Master Contact Sheet (5 rows x 4 cols) showcasing Hover, Aerial Snatch Flight Trio, & Combat!
    picks = [
        # (clip, t, label, show_card, flip_x, ox, oy, scale)
        # Row 1: Hover Aerodynamics & Smug Holding Swagger
        ('idle_loop',         0.13, '1. Idle Upstroke (Carpal Fold -45°)',       False, False, 255, 342, 0.245),
        ('idle_loop',         0.45, '2. Idle Downstroke (Primaries Open +14.5°)',  False, False, 255, 342, 0.245),
        ('holding_idle_loop', 0.22, '3. Holding Idle (Clamped -15.2° + Card!)',    True,  False, 255, 342, 0.245),
        ('holding_idle_loop', 0.92, '4. Holding Swagger (Jaunty Card Pendulum)',   True,  False, 255, 342, 0.245),

        # Row 2: Cross-Carriage Snatch Flight (swoop_dive -> snatch!)
        ('swoop_dive',        0.11, '5. Swoop Dive Takeoff (Downstroke + Pitch)',  False, False, 260, 342, 0.240),
        ('swoop_dive',        0.34, '6. Swoop Dive Rush (Wide Beak +25° + Tuck)',  False, False, 255, 342, 0.240),
        ('snatch',            0.10, '7. Snatch Air-Brake Flare (Wide Wings+Jaw)',  False, False, 265, 342, 0.240),
        ('snatch',            0.16, '8. Snatch CHOMP @ 0.16s (Card + Smear!)',     True,  False, 290, 342, 0.240),

        # Row 3: Snatch Yank & Triumphant Fly-Back (rendered mirrored -> heading right back to perch!)
        ('snatch',            0.30, '9. Snatch Upward Yank (Card + 2 Feathers)',   True,  False, 270, 342, 0.235),
        ('fly_back',          0.08, '10. Fly Back Beat #1 (Mirrored-> Slipstream)',True,  True,  265, 342, 0.235),
        ('fly_back',          0.29, '11. Fly Back Beat #2 (Tuck + Wake Feathers)', True,  True,  265, 342, 0.235),
        ('fly_back',          0.53, '12. Fly Back Perch Brake (Shadow Returning)', True,  False, 255, 342, 0.240),

        # Row 4: Combat Moves & Startled Drop
        ('attack',            0.38, '13. Attack Peck HIT @ 0.38s (Smear!)',        False, False, 310, 342, 0.235),
        ('cast',              0.45, '14. Cast Gale #1 HIT @ 0.45s (Soot+Feather!)',False, False, 325, 342, 0.222),
        ('cast',              0.76, '15. Cast Gale #2 (Double Soot + Feathers!)',  False, False, 330, 342, 0.222),
        ('drop',              0.15, '16. Drop! Startled Spit (+28°) + 3 Feathers', False, False, 245, 342, 0.235),

        # Row 5: Reactions, Buff, Die & Entrance
        ('hurt',              0.14, '17. Hurt Recoil + 2 Loose Feathers',          False, False, 245, 342, 0.235),
        ('power_up',          0.40, '18. Power Up (Wing Flare + Twin Squawk!)',    False, False, 255, 342, 0.235),
        ('die',               0.28, '19. Die Knock-Up (Soot + 3 Feathers)',        False, False, 255, 342, 0.232),
        ('die',               1.12, '20. Die Grounded Flush on Floor (y ~ 0!)',    False, False, 240, 342, 0.245),
    ]

    cw, ch = 500, 380
    sheet = Image.new('RGB', (cw * 4, ch * 5), (20, 22, 30))
    for idx, (cname, t0, label, show_card, flip_x, ox, oy, sc) in enumerate(picks):
        fr = min(sim_cache[cname], key=lambda f: abs(f['t'] - t0))
        img_arr = render_pose(rig, sk, parts_im, fr, W=cw, H=ch, ox=ox, oy=oy, scale=sc, show_card=show_card, flip_x=flip_x)
        tile = Image.fromarray(img_arr)
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 26], fill=(16, 18, 26))
        col_txt = (158, 242, 188) if show_card else (248, 226, 152)
        d.text((10, 6), label, fill=col_txt)
        sheet.paste(tile, ((idx % 4) * cw, (idx // 4) * ch))

    sheet.save(SCRATCH_OUT)
    print(f'Saved 20-pose contact sheet -> {SCRATCH_OUT}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err >= 0.001
        or loop_rot_err >= 0.0001
        or beak_card_spjson_max_err >= 0.5
        or beak_card_head_dist_err >= 0.5
        or wr_near_min < -46.1
        or wr_near_max > 15.1
        or wr_far_min < -38.1
        or wr_far_max > 24.1
        or holding_jaw_max > -14.5
        or swoop_jaw_max < 24.0
        or swoop_torso_max < 22.0
        or swoop_leg_max < 40.0
        or swoop_shadow_start < 0.99
        or swoop_shadow_min > 0.14
        or snatch_hit_jaw > -14.5
        or snatch_end_jaw > -14.5
        or snatch_shadow_max > 0.15
        or flyback_jaw_max > -14.5
        or flyback_card_max < 15.0
        or flyback_shadow_mid > 0.15
        or flyback_shadow_end < 0.99
        or drop_jaw_max < 27.0
        or drop_head_min > -18.0
        or max_soot_alpha > 0.541
        or max_smear_alpha > 0.601
        or die_final_min_y < -15.0
        or die_final_min_y > 12.0
    )
    if failed:
        print('VALIDATION FAILED!')
        raise SystemExit(1)
    print('ALL 60Hz V2 MASTER PASS VALIDATION CHECKS PASSED!')


if __name__ == '__main__':
    main()
