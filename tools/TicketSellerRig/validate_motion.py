"""60Hz Mesh-Deformed Motion Validator, Foot-Skate / Flat-Sole Audit, 16-Pose Contact Sheet & 6x8 Motion Strip for ThingsTicketSeller."""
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
from rigkit import load_rig, simulate  # noqa: E402

SPJSON = ROOT / 'STS2_Things/animations/monsters/ticket_seller/ticket_seller.spjson'
SKEL_TRES = ROOT / 'STS2_Things/animations/monsters/ticket_seller/ticket_seller_skel_data.tres'
SCRATCH_DIR = HERE / 'scratch'
SCRATCH_DIR.mkdir(parents=True, exist_ok=True)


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


def bone_world_rot_deg(M: np.ndarray) -> float:
    return math.degrees(math.atan2(float(M[1, 0]), float(M[0, 0])))


def render_pose(rig, sk, parts_im, frame, W=400, H=340, ox=220, oy=298, scale=0.27):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 28.0
    canvas[..., 1] = 32.0
    canvas[..., 2] = 42.0
    canvas[..., 3] = 255.0
    cv2.line(canvas, (0, oy), (W, oy), (96, 102, 120, 255), 1)

    Wm = sk.world(frame['pose'])
    gt = frame['tint'] if len(frame['tint']) == 4 else tuple(frame['tint']) + (1.0,)
    for sl in rig['slots']:
        n = sl['name']
        if n in rigdef.GLOW_OF:
            ov = frame['slot_rgba'].get(n, (1.0, 1.0, 1.0, 1.0))
            a_val = frame['glow'].get(n, 0.0) * rigdef.GLOW_ALPHA * ov[3] * gt[3]
            col = (ov[0], ov[1], ov[2], a_val)
        else:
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
            x0, y0 = max(0, int(np.floor(t_dst[:, 0].min()))), max(0, int(np.floor(t_dst[:, 1].min())))
            x1, y1 = min(W, int(np.ceil(t_dst[:, 0].max())) + 1), min(H, int(np.ceil(t_dst[:, 1].max())) + 1)
            if x1 <= x0 or y1 <= y0:
                continue
            sx0, sy0 = max(0, int(np.floor(t_src[:, 0].min()))), max(0, int(np.floor(t_src[:, 1].min())))
            sx1, sy1 = min(pw, int(np.ceil(t_src[:, 0].max())) + 1), min(ph, int(np.ceil(t_src[:, 1].max())) + 1)
            if sx1 <= sx0 or sy1 <= sy0:
                continue
            patch = im[sy0:sy1, sx0:sx1]
            M = cv2.getAffineTransform(t_src - np.float32([sx0, sy0]), t_dst - np.float32([x0, y0]))
            warped = cv2.warpAffine(patch, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101)
            mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
            cv2.fillConvexPoly(mask, np.int32(np.round(t_dst - np.float32([x0, y0]))), 255)
            m_on = mask > 0
            sub = layer[y0:y1, x0:x1]
            sub[m_on] = np.maximum(sub[m_on], warped[m_on].astype(np.float32))

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a
    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def audit_planted_feet(sk, frames: list[dict], swing_windows: dict[str, list[tuple[float, float]]] | None = None):
    """Measure max planted-stance ankle world rotation (deg) and total X/Y drift (px) within each stance span."""
    max_rot = 0.0
    max_x_drift = 0.0
    max_y_drift = 0.0
    for side, bone in (('L', 'ankle_l'), ('R', 'ankle_r')):
        wins = (swing_windows or {}).get(side, [])
        rest_y = sk.setup[bone][1]
        seg_xs: list[float] = []
        for fr in frames:
            t = fr['t']
            in_swing = any(a < t < b for a, b in wins)
            Wm = sk.world(fr['pose'])
            M = Wm[bone]
            wx, wy = float(M[0, 2]), float(M[1, 2])
            if in_swing:
                if len(seg_xs) >= 2:
                    max_x_drift = max(max_x_drift, max(seg_xs) - min(seg_xs))
                seg_xs = []
            else:
                max_rot = max(max_rot, abs(bone_world_rot_deg(M)))
                max_y_drift = max(max_y_drift, abs(wy - rest_y))
                seg_xs.append(wx)
        if len(seg_xs) >= 2:
            max_x_drift = max(max_x_drift, max(seg_xs) - min(seg_xs))
    return max_rot, max_x_drift, max_y_drift


def main() -> None:
    rig, sk = load_rig()
    all_parts = list(rigdef.ORDER) + list(rigdef.GLOW_OF)
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_parts}

    W_rest = sk.world({})
    rest_areas = {}
    for sname in rigdef.ORDER:
        if sname in ('ground_shadow', 'bell_wave', 'ticket_1', 'ticket_2'):
            continue
        m = rig['mesh'][sname]
        rpts = deform_mesh(rig, sk, sname, W_rest)
        tris = m['tris']
        rest_areas[sname] = [
            (rpts[tris[k + 1]][0] - rpts[tris[k]][0]) * (rpts[tris[k + 2]][1] - rpts[tris[k]][1])
            - (rpts[tris[k + 2]][0] - rpts[tris[k]][0]) * (rpts[tris[k + 1]][1] - rpts[tris[k]][1])
            for k in range(0, len(tris), 3)
        ]

    neg_scales = 0
    inversions = 0
    inv_detail: dict[tuple[str, str], int] = {}
    loop_max_err = 0.0
    die_min_y = 9999.0
    max_reel_local_rot = 0.0
    sim_cache: dict[str, list[dict]] = {}

    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        sim_cache[cname] = frames
        for fi, fr in enumerate(frames):
            for bname, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
                if bname == 'reel':
                    max_reel_local_rot = max(max_reel_local_rot, abs(float(v[0])))
            Wm = sk.world(fr['pose'])
            for sname, ra in rest_areas.items():
                m = rig['mesh'][sname]
                pts = deform_mesh(rig, sk, sname, Wm)
                tris = m['tris']
                for ti, k in enumerate(range(0, len(tris), 3)):
                    area = (
                        (pts[tris[k + 1]][0] - pts[tris[k]][0]) * (pts[tris[k + 2]][1] - pts[tris[k]][1])
                        - (pts[tris[k + 2]][0] - pts[tris[k]][0]) * (pts[tris[k + 1]][1] - pts[tris[k]][1])
                    )
                    if ra[ti] * area < -1e-2:
                        inversions += 1
                        inv_detail[(cname, sname)] = inv_detail.get((cname, sname), 0) + 1
            if cname == 'die' and fi == len(frames) - 1:
                for sname in ('torso', 'head', 'cap', 'hand_bell', 'coin_case', 'leg_l', 'leg_r'):
                    pts = deform_mesh(rig, sk, sname, Wm)
                    die_min_y = min(die_min_y, float(pts[:, 1].min()))
        if loop:
            W0, W1 = sk.world(frames[0]['pose']), sk.world(frames[-1]['pose'])
            for b in sk.idx:
                loop_max_err = max(loop_max_err, float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2])))

    # Flat-sole & zero-skate foot audits
    idle_rot, idle_x_drift, idle_y_drift = audit_planted_feet(sk, sim_cache['idle_loop'])
    hostile_rot, hostile_x_drift, hostile_y_drift = audit_planted_feet(sk, sim_cache['hostile_idle_loop'])

    flee_wins: dict[str, list[tuple[float, float]]] = {'L': [], 'R': []}
    for side, st, dur_s, _dx, _lift in anims.Flee.STEPS:
        flee_wins[side].append((st, st + dur_s))
    flee_rot, flee_x_drift, flee_y_drift = audit_planted_feet(sk, sim_cache['flee'], flee_wins)

    summon_wins: dict[str, list[tuple[float, float]]] = {'L': [], 'R': []}
    for side, st, dur_s, _dx, _lift in anims.Summon.STEPS:
        summon_wins[side].append((st, st + dur_s))
    summon_rot, summon_x_drift, summon_y_drift = audit_planted_feet(sk, sim_cache['summon'], summon_wins)

    # Secondary physics liveliness telemetry (idle_loop)
    idle_cc = [fr['pose'].get('coin_case', (0.0,))[0] for fr in sim_cache['idle_loop']]
    idle_r3 = [fr['pose'].get('ribbon_3', (0.0,))[0] for fr in sim_cache['idle_loop']]
    hos_cc = [fr['pose'].get('coin_case', (0.0,))[0] for fr in sim_cache['hostile_idle_loop']]
    hos_r3 = [fr['pose'].get('ribbon_3', (0.0,))[0] for fr in sim_cache['hostile_idle_loop']]

    print('TicketSeller 60Hz Validation:')
    print(f'  negative_scales = {neg_scales}')
    print(f'  mesh_inversions = {inversions}')
    if inv_detail:
        for (cn, sn), cnt in sorted(inv_detail.items()):
            print(f'    INV {cn}.{sn}: {cnt}')
    print(f'  loop_max_err_px = {loop_max_err:.4f}')
    print(f'  die_final_min_y = {die_min_y:.2f}')
    print(f'  max_reel_local_rot_deg = {max_reel_local_rot:.3f}')
    print(f'  idle_loop         planted_ankle_rot_deg={idle_rot:.3f}  stance_x_drift_px={idle_x_drift:.3f}  stance_y_drift_px={idle_y_drift:.3f}')
    print(f'  hostile_idle_loop planted_ankle_rot_deg={hostile_rot:.3f}  stance_x_drift_px={hostile_x_drift:.3f}  stance_y_drift_px={hostile_y_drift:.3f}')
    print(f'  flee              planted_ankle_rot_deg={flee_rot:.3f}  stance_x_drift_px={flee_x_drift:.3f}  stance_y_drift_px={flee_y_drift:.3f}')
    print(f'  summon            planted_ankle_rot_deg={summon_rot:.3f}  stance_x_drift_px={summon_x_drift:.3f}  stance_y_drift_px={summon_y_drift:.3f}')
    print(f'  idle_physics      coin_case=[{min(idle_cc):+.1f}, {max(idle_cc):+.1f}] deg  ribbon_3=[{min(idle_r3):+.1f}, {max(idle_r3):+.1f}] deg')
    print(f'  hostile_physics   coin_case=[{min(hos_cc):+.1f}, {max(hos_cc):+.1f}] deg  ribbon_3=[{min(hos_r3):+.1f}, {max(hos_r3):+.1f}] deg')

    if SPJSON.exists():
        sp = json.loads(SPJSON.read_text('utf-8'))
        ev_map = {k: v.get('events') for k, v in sp['animations'].items() if 'events' in v}
        print(f'  packaged_spjson   bones={len(sp["bones"])} clips={len(sp["animations"])} events={ev_map}')
    if SKEL_TRES.exists():
        for line in SKEL_TRES.read_text('utf-8').splitlines():
            if 'default_mix' in line:
                print(f'  packaged_tres     {line.strip()}')

    # 1. 16-Pose 4x4 Contact Sheet covering all signature poses
    picks = [
        ('idle_loop',         0.74, 'Idle Dip + Sway L'),
        ('idle_loop',         2.06, 'Idle Rise + Sway R'),
        ('scan',              0.39, 'Scan Ding 1 (Gold)'),
        ('scan',              0.69, 'Scan Ding 2 (Gold)'),
        ('flee',              0.46, 'Flee Bow + Bell + Tip'),
        ('flee',              1.04, 'Flee Waddle Step L'),
        ('alert',             0.16, 'Alert +42px Cap Pop'),
        ('alert',             0.51, 'Alert Crimson Stomp'),
        ('hostile_idle_loop', 0.82, 'Hostile Deep Pump'),
        ('power_up',          0.20, 'PowerUp Press Crouch'),
        ('power_up',          0.42, 'PowerUp Boom 1!'),
        ('cast',              0.36, 'Cast Print Pop #2'),
        ('cast',              0.58, 'Cast Hit + 2x Ticket'),
        ('attack',            0.36, 'Attack Counterweight'),
        ('attack',            0.64, 'Attack Smash + CapHop'),
        ('die',               1.28, 'Die Collapsed'),
    ]
    cw, ch = 400, 340
    sheet = Image.new('RGB', (cw * 4, ch * 4), (20, 22, 30))
    for idx, (cname, ts, label) in enumerate(picks):
        best = min(sim_cache[cname], key=lambda f: abs(f['t'] - ts))
        bx_cam = best['pose'].get('body_root', (0.0, 0.0, 0.0))[1]
        tile_ox = 220 - int(round(bx_cam * 0.27)) if cname in ('flee', 'summon') and abs(bx_cam) > 40.0 else 220
        tile = Image.fromarray(render_pose(rig, sk, parts_im, best, W=cw, H=ch, ox=tile_ox))
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 24], fill=(16, 18, 26))
        d.text((8, 5), f'{label} ({ts:.2f}s)', fill=(246, 224, 152))
        sheet.paste(tile, ((idx % 4) * cw, (idx // 4) * ch))

    out_sheet = SCRATCH_DIR / 'ticket_seller_rig_sheet.png'
    sheet.save(out_sheet)
    print(f'Saved 16-pose TicketSeller contact sheet -> {out_sheet}')

    # 2. 6x8 Sequential Motion Strip (idle_loop, scan, power_up, cast, attack, flee)
    strip_clips = [
        ('idle_loop', [0.00, 0.44, 0.74, 1.44, 1.94, 2.06, 2.46, 2.82]),
        ('scan',      [0.00, 0.18, 0.30, 0.39, 0.54, 0.69, 0.86, 1.12]),
        ('power_up',  [0.00, 0.20, 0.34, 0.42, 0.56, 0.70, 0.94, 1.14]),
        ('cast',      [0.00, 0.22, 0.36, 0.46, 0.58, 0.68, 0.92, 1.18]),
        ('attack',    [0.00, 0.22, 0.36, 0.48, 0.58, 0.64, 0.72, 1.06]),
        ('flee',      [0.00, 0.28, 0.48, 0.71, 0.86, 1.04, 1.26, 1.48]),
    ]
    sw, sh = 300, 260
    strip = Image.new('RGB', (sw * 8, sh * 6), (20, 22, 30))
    for row_i, (cname, times) in enumerate(strip_clips):
        for col_i, ts in enumerate(times):
            best = min(sim_cache[cname], key=lambda f: abs(f['t'] - ts))
            bx_cam = best['pose'].get('body_root', (0.0, 0.0, 0.0))[1]
            tile_ox = 166 - int(round(bx_cam * 0.21)) if cname == 'flee' and abs(bx_cam) > 35.0 else 166
            tile = Image.fromarray(render_pose(rig, sk, parts_im, best, W=sw, H=sh, ox=tile_ox, oy=228, scale=0.21))
            d = ImageDraw.Draw(tile)
            d.rectangle([0, 0, sw, 22], fill=(16, 18, 26))
            d.text((6, 4), f'{cname} {best["t"]:.2f}s', fill=(246, 224, 152))
            strip.paste(tile, (col_i * sw, row_i * sh))

    out_strip = SCRATCH_DIR / 'ticket_seller_v6_motion_strip.png'
    strip.save(out_strip)
    print(f'Saved 6x8 sequential motion strip -> {out_strip}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err > 0.05
        or max_reel_local_rot > 6.0
        or idle_rot > 0.05 or idle_x_drift > 0.05 or idle_y_drift > 0.05
        or hostile_rot > 0.05 or hostile_x_drift > 0.05 or hostile_y_drift > 0.05
        or flee_rot > 0.05 or flee_x_drift > 0.05 or flee_y_drift > 0.05
        or summon_rot > 0.05 or summon_x_drift > 0.05 or summon_y_drift > 0.05
        or die_min_y < -45.0
    )
    if failed:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
