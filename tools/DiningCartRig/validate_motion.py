"""60Hz Mesh-Deformed Motion Validator, Zero-Skate Wheel Rolling Auditor & 12-Pose Contact Sheet for ThingsDiningCart."""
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

SPJSON = ROOT / 'STS2_Things/animations/monsters/dining_cart/dining_cart.spjson'
SCRATCH_OUT = HERE / 'scratch' / 'dining_cart_rig_sheet.png'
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


def render_pose(rig, sk, parts_im, frame, W=440, H=360, ox=236, oy=312, scale=0.28):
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


def main() -> None:
    rig, sk = load_rig()
    all_parts = list(rigdef.ORDER) + list(rigdef.GLOW_OF)
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_parts}

    neg_scales = 0
    inversions = 0
    inv_details: list[str] = []
    loop_max_err = 0.0
    die_min_y = 9999.0
    die_min_by_part: dict[str, float] = {}
    max_wheel_roll_err_deg = 0.0
    max_idle_wheel_y_drift = 0.0
    max_idle_wheel_roll_err_deg = 0.0
    max_wheel_radius_wobble_px = 0.0
    idle_susp_y_min = 9999.0
    idle_susp_y_max = -9999.0
    idle_dx_min = 9999.0
    idle_dx_max = -9999.0
    idle_cloth_sway_deg = 0.0
    cast_cloth_sway_deg = 0.0

    W_rest = sk.world({})
    rest_areas = {}
    for sname in rigdef.ORDER:
        if sname in ('ground_shadow', 'steam_puff', 'shatter_sparks'):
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

            # Audit exact synchronized wheel rolling kinematics on all rolling clips (non-die)
            if cname != 'die':
                cart_dx = float(fr['pose'].get('cart_base', (0, 0, 0, 1, 1, 0, 0))[1])
                for wn, (_, _, rx, ry) in rigdef.WHEEL_GEOM.items():
                    actual_r = float(fr['pose'].get(wn, (0, 0, 0, 1, 1, 0, 0))[0])
                    expected_r = -math.degrees(cart_dx / rx)
                    max_wheel_roll_err_deg = max(max_wheel_roll_err_deg, abs(actual_r - expected_r))
                    # Check elliptical vertical radius constancy (0.00px egg-wobble!)
                    M_face = Wm[f'{wn}_face']
                    # Check bottom contact point (0, -ry) in wheel_face local space stays at y_hub - ry!
                    # Actually check maximum vertical extent of the rotated ellipse!
                    # A circle (rx cos t, ry sin t) maps under M_face's 2x2 A to sqrt((A[1,0]*rx)^2 + (A[1,1]*ry)^2)!
                    max_y_rad = math.hypot(float(M_face[1, 0]) * rx, float(M_face[1, 1]) * ry)
                    max_wheel_radius_wobble_px = max(max_wheel_radius_wobble_px, abs(max_y_rad - ry))

            if cname == 'idle_loop':
                cart_dx_idle = float(fr['pose'].get('cart_base', (0, 0, 0, 1, 1, 0, 0))[1])
                ch_y_idle = float(fr['pose'].get('chassis', (0, 0, 0, 1, 1, 0, 0))[2])
                idle_dx_min = min(idle_dx_min, cart_dx_idle)
                idle_dx_max = max(idle_dx_max, cart_dx_idle)
                idle_susp_y_min = min(idle_susp_y_min, ch_y_idle)
                idle_susp_y_max = max(idle_susp_y_max, ch_y_idle)
                c1_r = abs(float(fr['pose'].get('cloth_1', (0,))[0]))
                c2_r = abs(float(fr['pose'].get('cloth_2', (0,))[0]))
                idle_cloth_sway_deg = max(idle_cloth_sway_deg, c1_r, c2_r)
                for wn, (_, _, rx, _) in rigdef.WHEEL_GEOM.items():
                    y_now = float(Wm[f'{wn}_hub'][1, 2])
                    y_rest = sk.setup[f'{wn}_hub'][1]
                    max_idle_wheel_y_drift = max(max_idle_wheel_y_drift, abs(y_now - y_rest))
                    actual_r = float(fr['pose'].get(wn, (0, 0, 0, 1, 1, 0, 0))[0])
                    expected_r = -math.degrees(cart_dx_idle / rx)
                    max_idle_wheel_roll_err_deg = max(max_idle_wheel_roll_err_deg, abs(actual_r - expected_r))
            elif cname == 'cast':
                c1_r = abs(float(fr['pose'].get('cloth_1', (0,))[0]))
                c2_r = abs(float(fr['pose'].get('cloth_2', (0,))[0]))
                cast_cloth_sway_deg = max(cast_cloth_sway_deg, c1_r, c2_r)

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
                for sname in ('chassis', 'cloche_front', 'chafing_base', 'soup_pot', 'carafe',
                              'wheel_bl', 'wheel_br', 'wheel_fl', 'wheel_fr', 'axles'):
                    pts = deform_mesh(rig, sk, sname, Wm)
                    my = float(pts[:, 1].min())
                    die_min_by_part[sname] = round(my, 1)
                    die_min_y = min(die_min_y, my)

        if loop:
            W0 = sk.world(frames[0]['pose'])
            W1 = sk.world(frames[-1]['pose'])
            for b in sk.idx:
                err = float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2]))
                loop_max_err = max(loop_max_err, err)

    print('60Hz Validation Summary (ThingsDiningCart):')
    print(f'  negative_scales            = {neg_scales}')
    print(f'  mesh_inversions            = {inversions}')
    if inv_details:
        print(f'  inversion_samples          = {inv_details}')
    print(f'  loop_max_err_px            = {loop_max_err:.4f}')
    print(f'  max_wheel_roll_err_deg     = {max_wheel_roll_err_deg:.6f} deg')
    print(f'  max_wheel_wobble_px        = {max_wheel_radius_wobble_px:.6f} px')
    print(f'  idle_wheel_y_drift_px      = {max_idle_wheel_y_drift:.4f} px')
    print(f'  idle_wheel_roll_err_deg    = {max_idle_wheel_roll_err_deg:.6f} deg')
    print(f'  idle_susp_y_range_px       = [{idle_susp_y_min:.2f}, {idle_susp_y_max:.2f}]')
    print(f'  idle_cart_dx_range_px      = [{idle_dx_min:.2f}, {idle_dx_max:.2f}]')
    print(f'  cloth_peak_sway_deg        = idle:{idle_cloth_sway_deg:.2f} deg, cast:{cast_cloth_sway_deg:.2f} deg')
    print(f'  die_final_min_y            = {die_min_y:.2f}  by_part={die_min_by_part}')

    sp = json.loads(SPJSON.read_text('utf-8'))
    sk_meta = sp['skeleton']
    print(f'  skeleton_bounds            = x={sk_meta["x"]}, y={sk_meta["y"]}, size={sk_meta["width"]}x{sk_meta["height"]}')
    print(f'  packaged_bones             = {len(sp["bones"])}')
    print(f'  packaged_clips ({len(sp["animations"])})         = {list(sp["animations"].keys())}')
    print(f'  packaged_events            = { {k: v.get("events") for k, v in sp["animations"].items() if "events" in v} }')

    # 12-Pose 4x3 Contact Sheet covering ALL 8 clips & key V6 visual beats!
    picks = [
        ('idle_loop', 0.55, '1. Idle Rail Clack (0.55s)'),
        ('idle_loop', 1.72, '2. Idle Vent Peek + Steam'),
        ('cast',      0.48, '3. Cast Warm Platter (hit)'),
        ('cast',      0.54, '4. Cast Open Overshoot'),
        ('power_up',  0.22, '5. PowerUp Boiler Crouch'),
        ('power_up',  0.48, '6. PowerUp Surge + Steam'),
        ('attack',    0.20, '7. Attack Roll-Back Coil'),
        ('attack',    0.44, '8. Attack Bumper Ram (hit)'),
        ('hurt',      0.12, '9. Hurt Clatter + Recoil'),
        ('summon',    0.57, '10. Summon Express Brake'),
        ('die',       0.62, '11. Die Shatter Slam!'),
        ('die',       1.25, '12. Die Wrecked Final Rest'),
    ]

    cw, ch = 440, 360
    sheet = Image.new('RGB', (cw * 4, ch * 3), (20, 22, 30))
    for idx, (cname, ts, label) in enumerate(picks):
        frs = sim_cache[cname]
        best = min(frs, key=lambda f: abs(f['t'] - ts))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, best, W=cw, H=ch))
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 26], fill=(14, 16, 24))
        d.text((10, 6), label, fill=(248, 226, 152))
        sheet.paste(tile, ((idx % 4) * cw, (idx // 4) * ch))

    sheet.save(SCRATCH_OUT)
    print(f'Saved 12-pose contact sheet -> {SCRATCH_OUT}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err >= 0.05
        or max_wheel_roll_err_deg > 1e-3
        or max_idle_wheel_roll_err_deg > 1e-3
        or max_wheel_radius_wobble_px > 0.05
        or max_idle_wheel_y_drift > 0.05
        or die_min_y < -30.0
    )
    if failed:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
