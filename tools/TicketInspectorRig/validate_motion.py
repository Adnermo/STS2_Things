"""60Hz Mesh-Deformed Motion Validator, Flat-Sole/Foot-Skate Auditor, 20-Pose Sheet & 6x8 Motion Strip for ThingsTicketInspector."""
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

SPJSON = ROOT / 'STS2_Things/animations/monsters/ticket_inspector/ticket_inspector.spjson'
SCRATCH_DIR = HERE / 'scratch'
SCRATCH_DIR.mkdir(parents=True, exist_ok=True)
SHEET_OUT = SCRATCH_DIR / 'ticket_inspector_rig_sheet.png'
STRIP_OUT = SCRATCH_DIR / 'ticket_inspector_v6_motion_strip.png'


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


def _world_rot_deg(M: np.ndarray) -> float:
    return math.degrees(math.atan2(float(M[1, 0]), float(M[0, 0])))


def render_pose(rig, sk, parts_im, frame, W=400, H=340, ox=230, oy=298, scale=0.26):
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
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _stance_audit(sk, frames: list[dict], stance_intervals: dict[str, list[tuple[float, float]]]) -> tuple[float, float, float]:
    """Return (max_planted_ankle_rot_deg, max_stance_x_drift_px, max_stance_y_lift_px) over specified intervals."""
    max_rot = 0.0
    max_x_drift = 0.0
    max_y_lift = 0.0
    for bone, intervals in stance_intervals.items():
        y_rest = sk.setup[bone][1]
        for t0, t1 in intervals:
            xs = []
            for fr in frames:
                if t0 <= fr['t'] <= t1:
                    M = sk.world(fr['pose'])[bone]
                    xs.append(float(M[0, 2]))
                    max_y_lift = max(max_y_lift, abs(float(M[1, 2]) - y_rest))
                    max_rot = max(max_rot, abs(_world_rot_deg(M)))
            if len(xs) >= 2:
                max_x_drift = max(max_x_drift, max(xs) - min(xs))
    return max_rot, max_x_drift, max_y_lift


def main() -> None:
    rig, sk = load_rig()
    all_parts = list(rigdef.ORDER) + list(rigdef.GLOW_OF)
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_parts}

    neg_scales = 0
    inversions = 0
    inv_details: list[str] = []
    loop_max_err = 0.0
    die_min_y = 9999.0
    max_planted_ankle_rot_all = 0.0
    min_arm_r_world_rot = 999.0
    max_arm_r_world_rot = -999.0
    min_arm_r_local_rot = 999.0
    max_arm_r_local_rot = -999.0
    lantern_ranges: dict[str, tuple[float, float]] = {}

    W_rest = sk.world({})
    rest_areas = {}
    for sname in rigdef.ORDER:
        if sname in ('ground_shadow', 'scan_beam', 'punch_spark', 'ticket_1', 'ticket_2', 'ticket_3'):
            continue
        m = rig['mesh'][sname]
        rpts = deform_mesh(rig, sk, sname, W_rest)
        tris = m['tris']
        areas = []
        for k in range(0, len(tris), 3):
            p0, p1, p2 = rpts[tris[k]], rpts[tris[k + 1]], rpts[tris[k + 2]]
            areas.append((p1[0] - p0[0]) * (p2[1] - p0[1]) - (p2[0] - p0[0]) * (p1[1] - p0[1]))
        rest_areas[sname] = areas

    sim_cache: dict[str, list[dict]] = {}
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        sim_cache[cname] = frames
        lan_min, lan_max = 999.0, -999.0
        for fi, fr in enumerate(frames):
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
            Wm = sk.world(fr['pose'])
            arm_r_loc = fr['pose'].get('arm_r_sh', (0.0,))[0]
            arm_r_w = _world_rot_deg(Wm['arm_r_sh'])
            min_arm_r_local_rot = min(min_arm_r_local_rot, arm_r_loc)
            max_arm_r_local_rot = max(max_arm_r_local_rot, arm_r_loc)
            min_arm_r_world_rot = min(min_arm_r_world_rot, arm_r_w)
            max_arm_r_world_rot = max(max_arm_r_world_rot, arm_r_w)
            lan_w = _world_rot_deg(Wm['lantern'])
            lan_min = min(lan_min, lan_w)
            lan_max = max(lan_max, lan_w)

            # Audit planted ankles strictly on stationary floor-stance frames (not mid-push-off!)
            if 0 < fi < len(frames) - 1:
                Wm_prev = sk.world(frames[fi - 1]['pose'])
                Wm_next = sk.world(frames[fi + 1]['pose'])
                for ab in ('ankle_l', 'ankle_r'):
                    Ma = Wm[ab]
                    y_rest = sk.setup[ab][1]
                    if (
                        abs(float(Ma[1, 2]) - y_rest) <= 0.25
                        and abs(float(Wm_prev[ab][1, 2]) - y_rest) <= 0.25
                        and abs(float(Wm_next[ab][1, 2]) - y_rest) <= 0.25
                        and abs(float(Wm_next[ab][0, 2]) - float(Wm_prev[ab][0, 2])) <= 0.2
                    ):
                        max_planted_ankle_rot_all = max(max_planted_ankle_rot_all, abs(_world_rot_deg(Ma)))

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
                for sname in ('torso', 'head', 'cap', 'leg_l', 'leg_r'):
                    pts = deform_mesh(rig, sk, sname, Wm)
                    die_min_y = min(die_min_y, float(pts[:, 1].min()))
        lantern_ranges[cname] = (lan_min, lan_max)
        if loop:
            W0 = sk.world(frames[0]['pose'])
            W1 = sk.world(frames[-1]['pose'])
            for b in sk.idx:
                err = float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2]))
                loop_max_err = max(loop_max_err, err)

    idle_rot, idle_x_drift, idle_y_lift = _stance_audit(
        sk, sim_cache['idle_loop'], {'ankle_l': [(0.0, 3.60)], 'ankle_r': [(0.0, 3.60)]}
    )
    hostile_rot, hostile_x_drift, hostile_y_lift = _stance_audit(
        sk, sim_cache['hostile_idle_loop'], {'ankle_l': [(0.0, 2.00)], 'ankle_r': [(0.0, 2.00)]}
    )
    flee_rot, flee_x_drift, flee_y_lift = _stance_audit(
        sk,
        sim_cache['flee'],
        {
            'ankle_l': [(0.24, 0.96), (1.22, 1.40)],
            'ankle_r': [(0.00, 0.74), (1.00, 1.18), (1.44, 1.65)],
        },
    )
    summon_rot, summon_x_drift, summon_y_lift = _stance_audit(
        sk,
        sim_cache['summon'],
        {
            'ankle_l': [(0.24, 0.42), (0.64, 0.85)],
            'ankle_r': [(0.00, 0.22), (0.44, 0.62), (0.82, 0.85)],
        },
    )

    print('60Hz Validation Summary:')
    print(f'  negative_scales            = {neg_scales}')
    print(f'  mesh_inversions            = {inversions}')
    if inv_details:
        print(f'  inversion_samples          = {inv_details}')
    print(f'  loop_max_err_px            = {loop_max_err:.4f}')
    print(f'  die_final_min_y            = {die_min_y:.2f}')
    print(f'  max_planted_ankle_rot_all  = {max_planted_ankle_rot_all:.4f} deg')
    print(f'  idle_loop   stance audit   = rot:{idle_rot:.4f} deg, x_drift:{idle_x_drift:.4f} px, y_lift:{idle_y_lift:.4f} px')
    print(f'  hostile     stance audit   = rot:{hostile_rot:.4f} deg, x_drift:{hostile_x_drift:.4f} px, y_lift:{hostile_y_lift:.4f} px')
    print(f'  flee        stance audit   = rot:{flee_rot:.4f} deg, x_drift:{flee_x_drift:.4f} px, y_lift:{flee_y_lift:.4f} px')
    print(f'  summon      stance audit   = rot:{summon_rot:.4f} deg, x_drift:{summon_x_drift:.4f} px, y_lift:{summon_y_lift:.4f} px')
    print(f'  arm_r_sh local range       = {min_arm_r_local_rot:+.2f}..{max_arm_r_local_rot:+.2f} deg')
    print(f'  arm_r_sh world range       = {min_arm_r_world_rot:+.2f}..{max_arm_r_world_rot:+.2f} deg')
    for cname in ('idle_loop', 'hostile_idle_loop', 'scan', 'cast', 'attack', 'multi_attack', 'flee'):
        lo, hi = lantern_ranges[cname]
        print(f'  lantern world [{cname:17s}] = {lo:+.1f}..{hi:+.1f} deg')

    sp = json.loads(SPJSON.read_text('utf-8'))
    print(f'  packaged_bones             = {len(sp["bones"])}')
    print(f'  packaged_clips ({len(sp["animations"])})        = {list(sp["animations"].keys())}')
    print(f'  packaged_events            = { {k: v.get("events") for k, v in sp["animations"].items() if "events" in v} }')

    picks = [
        ('idle_loop', 0.00, 'Calm Idle 0.00s'),
        ('idle_loop', 0.78, 'Calm Sway+Lantern 0.78s'),
        ('scan', 0.64, 'Turn1 Scan Sweep'),
        ('flee', 0.48, 'Turn2 Tip Cap!'),
        ('flee', 1.09, 'Turn2 March Exit'),
        ('alert', 0.16, 'Alert Cap +44px Pop'),
        ('alert', 0.52, 'Alert RED Clamp!'),
        ('hostile_idle_loop', 0.00, 'Hostile Idle A'),
        ('hostile_idle_loop', 0.86, 'Hostile Prowl Snap'),
        ('power_up', 0.56, 'PowerUp Lantern'),
        ('cast', 0.33, 'Tickets Pulse #2'),
        ('cast', 0.44, 'Tickets Deep Coil'),
        ('cast', 0.62, 'Tickets + Clamp!'),
        ('attack', 0.33, 'Heavy Rising Hoist'),
        ('attack', 0.52, 'Heavy Slam + Cap Hop!'),
        ('multi_attack', 0.36, 'Double Cleave #1'),
        ('multi_attack', 0.72, 'Double Cross #2'),
        ('hurt_hostile', 0.12, 'Hostile Whip Hurt'),
        ('die', 0.54, 'Die Stage1 Buckle'),
        ('die', 1.25, 'Die Grounded'),
    ]

    cw, ch = 400, 340
    sheet = Image.new('RGB', (cw * 5, ch * 4), (20, 22, 30))
    for idx, (cname, ts, label) in enumerate(picks):
        frs = sim_cache[cname]
        best = min(frs, key=lambda f: abs(f['t'] - ts))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, best, W=cw, H=ch))
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 24], fill=(16, 18, 26))
        d.text((8, 5), label, fill=(246, 224, 152))
        col = idx % 5
        row = idx // 5
        sheet.paste(tile, (col * cw, row * ch))

    sheet.save(SHEET_OUT)
    print(f'Saved 20-pose contact sheet -> {SHEET_OUT}')

    # 6x8 sequential motion strip across key V6 showcase clips!
    strip_clips = [
        ('idle_loop',    [0.00, 0.48, 0.96, 1.44, 1.92, 2.20, 2.64, 3.12]),
        ('scan',         [0.00, 0.16, 0.36, 0.58, 0.82, 1.02, 1.22, 1.42]),
        ('cast',         [0.00, 0.24, 0.33, 0.44, 0.62, 0.74, 0.96, 1.22]),
        ('multi_attack', [0.00, 0.16, 0.36, 0.52, 0.64, 0.72, 0.86, 1.18]),
        ('attack',       [0.00, 0.18, 0.33, 0.44, 0.48, 0.55, 0.68, 1.04]),
        ('flee',         [0.00, 0.20, 0.44, 0.58, 0.76, 0.96, 1.16, 1.38]),
    ]
    sw, sh = 300, 260
    strip = Image.new('RGB', (sw * 8, sh * len(strip_clips)), (18, 20, 28))
    for r_idx, (cname, ts_list) in enumerate(strip_clips):
        frs = sim_cache[cname]
        for c_idx, ts in enumerate(ts_list):
            best = min(frs, key=lambda f: abs(f['t'] - ts))
            tile = Image.fromarray(render_pose(rig, sk, parts_im, best, W=sw, H=sh, ox=168, oy=232, scale=0.20))
            d = ImageDraw.Draw(tile)
            d.rectangle([0, 0, sw, 20], fill=(14, 16, 24))
            d.text((6, 4), f'{cname} {best["t"]:.2f}s', fill=(246, 224, 152))
            strip.paste(tile, (c_idx * sw, r_idx * sh))

    strip.save(STRIP_OUT)
    print(f'Saved 6x8 motion strip      -> {STRIP_OUT}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err >= 0.05
        or max_planted_ankle_rot_all > 0.05
        or idle_rot > 0.05 or idle_x_drift > 0.05 or idle_y_lift > 0.05
        or hostile_rot > 0.05 or hostile_x_drift > 0.05 or hostile_y_lift > 0.05
        or flee_rot > 0.05 or flee_x_drift > 0.05 or flee_y_lift > 0.05
        or summon_rot > 0.05 or summon_x_drift > 0.05 or summon_y_lift > 0.05
        or die_min_y < -35.0
    )
    if failed:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
