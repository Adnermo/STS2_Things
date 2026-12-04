"""60Hz Mesh-Deformed Motion Validator, Flat-Sole/Foot-Skate Auditor & 16-Pose Contact Sheet for ThingsDiningCarWaiter."""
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

SPJSON = ROOT / 'STS2_Things/animations/monsters/dining_car_waiter/dining_car_waiter.spjson'
SCRATCH_OUT = HERE / 'scratch' / 'dining_waiter_rig_sheet.png'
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


def _world_rot_deg(M: np.ndarray) -> float:
    return math.degrees(math.atan2(float(M[1, 0]), float(M[0, 0])))


def render_pose(rig, sk, parts_im, frame, W=440, H=360, ox=250, oy=314, scale=0.27):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 26.0
    canvas[..., 1] = 30.0
    canvas[..., 2] = 40.0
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

    W_rest = sk.world({})
    rest_areas = {}
    for sname in rigdef.ORDER:
        if sname in ('ground_shadow', 'steam_puff', 'platter_slash', 'tea_splash'):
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
        for fi, fr in enumerate(frames):
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
            Wm = sk.world(fr['pose'])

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
                for sname in ('torso', 'head', 'head_cloche', 'platter', 'tray_cloche', 'leg_l', 'leg_r'):
                    pts = deform_mesh(rig, sk, sname, Wm)
                    die_min_y = min(die_min_y, float(pts[:, 1].min()))

        if loop:
            W0 = sk.world(frames[0]['pose'])
            W1 = sk.world(frames[-1]['pose'])
            for b in sk.idx:
                err = float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2]))
                loop_max_err = max(loop_max_err, err)

    idle_rot, idle_x_drift, idle_y_lift = _stance_audit(
        sk, sim_cache['idle_loop'], {'ankle_l': [(0.0, 3.40)], 'ankle_r': [(0.0, 3.40)]}
    )
    out_rot, out_x_drift, out_y_lift = _stance_audit(
        sk, sim_cache['outraged_idle_loop'], {'ankle_l': [(0.0, 1.85)], 'ankle_r': [(0.0, 1.85)]}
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
    print(f'  outraged    stance audit   = rot:{out_rot:.4f} deg, x_drift:{out_x_drift:.4f} px, y_lift:{out_y_lift:.4f} px')
    print(f'  summon      stance audit   = rot:{summon_rot:.4f} deg, x_drift:{summon_x_drift:.4f} px, y_lift:{summon_y_lift:.4f} px')

    sp = json.loads(SPJSON.read_text('utf-8'))
    print(f'  packaged_bones             = {len(sp["bones"])}')
    print(f'  packaged_clips ({len(sp["animations"])})        = {list(sp["animations"].keys())}')
    print(f'  packaged_events            = { {k: v.get("events") for k, v in sp["animations"].items() if "events" in v} }')

    # 16-Pose 4x4 Contact Sheet covering ALL 14 clips & signature visual moments!
    picks = [
        ('idle_loop',          0.00, '1. Idle Rest 0.00s'),
        ('idle_loop',          2.24, '2. Idle Cloche Peek'),
        ('outraged_idle_loop', 0.78, '3. Outraged Steam Idle'),
        ('serve',              0.54, '4. Serve Open + Steam!'),
        ('bow',                0.46, '5. Delighted Bow + Tip'),
        ('alert',              0.15, '6. Alert Cloche Pop!'),
        ('alert',              0.44, '7. Alert Crimson Stomp'),
        ('cast',               0.30, '8. Cast Steam Coil'),
        ('cast',               0.58, '9. Cast Tea Splash!'),
        ('attack',             0.28, '10. Attack High Platter'),
        ('attack',             0.52, '11. Attack Bill Cleave!'),
        ('multi_attack',       0.36, '12. Multi #1 Platter Jab'),
        ('multi_attack',       0.72, '13. Multi #2 Tea Whip!'),
        ('power_up',           0.54, '14. PowerUp Flourish'),
        ('hurt',               0.10, '15. Hurt Balance Flinch'),
        ('die',                1.20, '16. Die Cloches Tumble'),
    ]

    cw, ch = 440, 360
    sheet = Image.new('RGB', (cw * 4, ch * 4), (20, 22, 30))
    for idx, (cname, ts, label) in enumerate(picks):
        frs = sim_cache[cname]
        best = min(frs, key=lambda f: abs(f['t'] - ts))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, best, W=cw, H=ch))
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 26], fill=(16, 18, 26))
        d.text((10, 6), label, fill=(248, 226, 152))
        col = idx % 4
        row = idx // 4
        sheet.paste(tile, (col * cw, row * ch))

    sheet.save(SCRATCH_OUT)
    print(f'Saved 16-pose contact sheet -> {SCRATCH_OUT}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err >= 0.05
        or idle_rot > 0.05 or idle_x_drift > 0.05 or idle_y_lift > 0.05
        or out_rot > 0.05 or out_x_drift > 0.05 or out_y_lift > 0.05
        or summon_rot > 0.05 or summon_x_drift > 0.05 or summon_y_lift > 0.05
        or die_min_y < -40.0
    )
    if failed:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
