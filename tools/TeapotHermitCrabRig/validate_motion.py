"""60Hz Mesh-Deformed Motion Validator, Jaw/Lid/Steam/Die-Grounding Auditor & 16-Pose Contact Sheet
for ThingsTeapotHermitCrab (茶壶寄居蟹)."""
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

SPJSON = ROOT / 'STS2_Things/animations/monsters/teapot_hermit_crab/teapot_hermit_crab.spjson'
SCRATCH_OUT = HERE / 'scratch' / 'teapot_hermit_crab_rig_sheet.png'
SCRATCH_OUT.parent.mkdir(parents=True, exist_ok=True)


def deform_mesh(rig, sk, slot_name: str, Wm: dict) -> np.ndarray:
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


def render_pose(rig, sk, parts_im, frame, W=500, H=390, ox=265, oy=338, scale=0.285):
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
    sp = json.loads(SPJSON.read_text('utf-8'))
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in rigdef.ORDER}

    neg_scales = 0
    inversions = 0
    inv_details: list[str] = []
    loop_max_err = 0.0
    loop_rot_err = 0.0
    max_steam_alpha = 0.0
    max_smear_alpha = 0.0
    die_min_y = 9999.0
    die_worst_part = ''
    die_lid_min_y = 9999.0
    die_lid_cx = 0.0
    atk_jaw_max = -999.0
    atk_jaw_min = 999.0
    boil_lid_max_y = 0.0
    hurt_lid_max_y = 0.0
    ma_shell_pitch_max = 0.0
    pu_shell_min_y = 999.0
    pu_bash_min_x = 999.0
    pu_min_y_all = 9999.0
    pu_worst_part = ''
    global_min_y = 9999.0
    global_worst_info = ''
    idle_foot_slide_max = 0.0
    boil_foot_slide_max = 0.0

    # Compute exact rest foot-tip local coordinates inside each `leg_*_tip` bone for planted-foot slide checks
    _foot_tips = {
        'fl': (rigdef.LEG_FL_TIP, 'leg_fl_tip'),
        'ml': (rigdef.LEG_ML_TIP, 'leg_ml_tip'),
        'mr': (rigdef.LEG_MR_TIP, 'leg_mr_tip'),
        'fr': (rigdef.LEG_FR_TIP, 'leg_fr_tip'),
    }
    _foot_local = {}
    for k, (pt, bname) in _foot_tips.items():
        sx_t = pt[0] - rigdef.ORIGIN[0]
        sy_t = rigdef.ORIGIN[1] - pt[1]
        bx, by = sk.setup[bname]
        _foot_local[k] = (bname, np.array([sx_t - bx, sy_t - by, 1.0], dtype=np.float64), np.array([sx_t, sy_t], dtype=np.float64))

    skip_inv = {'ground_shadow', 'spout_steam_1', 'spout_steam_2', 'lid_steam', 'scalding_jet', 'claw_smear'}
    W_rest = sk.world({})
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

    sim_cache: dict[str, list[dict]] = {}
    visible_body_parts = [s for s in rigdef.ORDER if s not in skip_inv and s != 'shell_cave_back']

    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        sim_cache[cname] = frames

        for fi, fr in enumerate(frames):
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1

            for sb in ('spout_steam_1', 'spout_steam_2', 'lid_steam', 'scalding_jet'):
                if sb in fr['slot_rgba']:
                    max_steam_alpha = max(max_steam_alpha, float(fr['slot_rgba'][sb][3]))
            if 'claw_smear' in fr['slot_rgba']:
                max_smear_alpha = max(max_smear_alpha, float(fr['slot_rgba']['claw_smear'][3]))

            if cname == 'attack':
                jr = fr['pose'].get('claw_l_jaw', (0.0,))[0]
                atk_jaw_max = max(atk_jaw_max, jr)
                atk_jaw_min = min(atk_jaw_min, jr)
            elif cname == 'boiling_idle_loop':
                boil_lid_max_y = max(boil_lid_max_y, fr['pose'].get('teapot_lid', (0, 0, 0))[2])
            elif cname == 'hurt':
                hurt_lid_max_y = max(hurt_lid_max_y, fr['pose'].get('teapot_lid', (0, 0, 0))[2])
            elif cname == 'multi_attack':
                ma_shell_pitch_max = max(ma_shell_pitch_max, fr['pose'].get('shell_root', (0.0,))[0])

            Wm = sk.world(fr['pose'])

            if cname == 'idle_loop':
                for k, (bname, loc_v, rest_v) in _foot_local.items():
                    w_tip = (Wm[bname] @ loc_v)[:2]
                    idle_foot_slide_max = max(idle_foot_slide_max, float(np.linalg.norm(w_tip - rest_v)))
            elif cname == 'boiling_idle_loop':
                boil_offsets = {'fl': (-7.0, 0.0), 'ml': (-3.0, 0.0), 'mr': (7.0, 0.0), 'fr': (9.0, 0.0)}
                for k, (bname, loc_v, rest_v) in _foot_local.items():
                    w_tip = (Wm[bname] @ loc_v)[:2]
                    target_v = rest_v + np.array(boil_offsets[k], dtype=np.float64)
                    boil_foot_slide_max = max(boil_foot_slide_max, float(np.linalg.norm(w_tip - target_v)))

            if cname == 'power_up':
                sy_drop = float(Wm['shell_root'][1, 2]) - float(W_rest['shell_root'][1, 2])
                pu_shell_min_y = min(pu_shell_min_y, sy_drop)
                pu_bash_min_x = min(pu_bash_min_x, float(Wm['body_root'][0, 2]) - float(W_rest['body_root'][0, 2]))
                for sname in visible_body_parts:
                    pts = deform_mesh(rig, sk, sname, Wm)
                    mn_p = float(pts[:, 1].min())
                    if mn_p < pu_min_y_all:
                        pu_min_y_all = mn_p
                        pu_worst_part = f'{sname}@{fr["t"]:.2f}s'

            for sname in visible_body_parts:
                pts = deform_mesh(rig, sk, sname, Wm)
                mn_g = float(pts[:, 1].min())
                if mn_g < global_min_y:
                    global_min_y = mn_g
                    global_worst_info = f'{cname}@{fr["t"]:.2f}s:{sname}'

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
                for sname in visible_body_parts:
                    pts = deform_mesh(rig, sk, sname, Wm)
                    mn = float(pts[:, 1].min())
                    if mn < die_min_y:
                        die_min_y = mn
                        die_worst_part = f'{sname}(min_y={mn:.2f})'
                    if sname == 'teapot_lid':
                        die_lid_min_y = mn
                        die_lid_cx = float(pts[:, 0].mean())

        if loop:
            W0 = sk.world(frames[0]['pose'])
            W1 = sk.world(frames[-1]['pose'])
            for b in sk.idx:
                err = float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2]))
                r_err = float(np.linalg.norm(W0[b][:2, :2] - W1[b][:2, :2]))
                loop_max_err = max(loop_max_err, err)
                loop_rot_err = max(loop_rot_err, r_err)

    required_clips = {
        'idle_loop', 'boiling_idle_loop', 'attack', 'multi_attack',
        'cast', 'power_up', 'hurt', 'die', 'summon', 'revive',
    }
    missing_clips = required_clips - set(sp['animations'].keys())

    print('60Hz Validation Summary (ThingsTeapotHermitCrab — 茶壶寄居蟹 V2 Master Pass):')
    print(f'  negative_scales            = {neg_scales}')
    print(f'  mesh_inversions            = {inversions}')
    if inv_details:
        print(f'  inversion_samples          = {inv_details}')
    print(f'  loop_max_err_px            = {loop_max_err:.4f} (rot_mat_err={loop_rot_err:.6f})')
    print(f'  idle_foot_slide_max_px     = {idle_foot_slide_max:.4f} (<= 0.50)')
    print(f'  boil_foot_slide_max_px     = {boil_foot_slide_max:.4f} (<= 0.50)')
    print(f'  max_steam_alpha            = {max_steam_alpha:.3f} (<= 0.561)')
    print(f'  max_smear_alpha            = {max_smear_alpha:.3f} (<= 0.651)')
    print(f'  die_final_min_y            = {die_min_y:.2f} (>= -22.0; worst={die_worst_part})')
    print(f'  die_lid_final              = min_y={die_lid_min_y:.2f} (>= -15.0), center_x={die_lid_cx:+.1f}px')
    print(f'  attack_claw_l_jaw_range    = [{atk_jaw_min:+.2f} .. {atk_jaw_max:+.2f}] deg (snap .. wide open!)')
    print(f'  boiling_lid_lift_max_px    = {boil_lid_max_y:.2f} px (>= 22.0)')
    print(f'  hurt_lid_lift_max_px       = {hurt_lid_max_y:.2f} px (>= 20.0)')
    print(f'  multi_attack_pitch_max_deg = {ma_shell_pitch_max:+.2f} deg (>= 22.0)')
    print(f'  power_up_bash_min_x_px     = {pu_bash_min_x:+.2f} px (<= -60.0)')
    print(f'  power_up_shell_drop_px     = {pu_shell_min_y:.2f} px (overall_min_y={pu_min_y_all:.2f}; worst={pu_worst_part})')
    print(f'  global_all_clips_min_y     = {global_min_y:.2f} px (worst={global_worst_info})')
    print(f'  packaged_bones             = {len(sp["bones"])}')
    print(f'  packaged_slots             = {len(sp["slots"])}')
    print(f'  packaged_clips ({len(sp["animations"])})        = {list(sp["animations"].keys())}')
    print(f'  packaged_events            = { {k: v.get("events") for k, v in sp["animations"].items() if "events" in v} }')

    # 16-Pose 4x4 Visual Contact Sheet (`scratch/teapot_hermit_crab_rig_sheet.png`)
    picks = [
        ('idle_loop',         0.00, '1. Idle Rest Grounded Stance', False),
        ('idle_loop',         0.80, '2. Idle Lid Sigh + Spout Steam Curl', False),
        ('idle_loop',         1.42, '3. Idle Crusher Heft + Snap Twitch', False),
        ('boiling_idle_loop', 0.21, '4. Boiling Pop #1 (+31px) + Twin & Lid Steam', False),
        ('boiling_idle_loop', 0.86, '5. Boiling Pop #2 (+27px) + Braced Guard', False),
        ('attack',            0.26, '6. Attack Windup: Jaw +47° Hang!', False),
        ('attack',            0.40, '7. Attack HIT (0.40s): Slam + Smear!', True),
        ('attack',            0.86, '8. Attack Fortified Shell-Hunch Guard!', False),
        ('multi_attack',      0.36, '9. Scalding Pour HIT #1 (0.36s): Jet!', True),
        ('multi_attack',      0.72, '10. Scalding Pour HIT #2 (0.72s): Stronger!', True),
        ('power_up',          0.25, '11. Brew Shell: Rear-Up & Coil Back!', False),
        ('power_up',          0.42, '12. Brew Shell HIT (0.42s): Shell-Bash Dash!', True),
        ('power_up',          0.70, '13. Brew Shell: Barricade Slam + Wild Lid!', False),
        ('hurt',              0.16, '14. Hurt Recoil: Lid Hop +25.5px & Duck', False),
        ('summon',            0.48, '15. Summon: Heavy Heave & Pincer Clack!', False),
        ('die',               1.25, '16. Die: Lid Tumbled Right + Grounded!', False),
    ]

    cw, ch = 500, 390
    sheet = Image.new('RGB', (cw * 4, ch * 4), (20, 22, 30))
    for idx, (cname, t0, label, is_wide) in enumerate(picks):
        fr = min(sim_cache[cname], key=lambda f: abs(f['t'] - t0))
        if is_wide:
            img_arr = render_pose(rig, sk, parts_im, fr, W=cw, H=ch, ox=312, oy=338, scale=0.255)
        else:
            img_arr = render_pose(rig, sk, parts_im, fr, W=cw, H=ch, ox=260, oy=338, scale=0.275)
        tile = Image.fromarray(img_arr)
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 26], fill=(16, 18, 26))
        d.text((10, 6), label, fill=(248, 226, 152))
        sheet.paste(tile, ((idx % 4) * cw, (idx // 4) * ch))

    sheet.save(SCRATCH_OUT)
    print(f'Saved 16-pose contact sheet -> {SCRATCH_OUT}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err >= 0.01
        or loop_rot_err >= 0.001
        or idle_foot_slide_max > 0.50
        or boil_foot_slide_max > 0.50
        or max_steam_alpha > 0.561
        or max_smear_alpha > 0.651
        or die_min_y < -22.0
        or die_lid_min_y < -15.0
        or bool(missing_clips)
        or atk_jaw_max < 42.0
        or atk_jaw_min > -14.0
        or boil_lid_max_y < 22.0
        or hurt_lid_max_y < 20.0
        or ma_shell_pitch_max < 22.0
        or pu_bash_min_x > -60.0
    )
    if failed:
        print('VALIDATION FAILED!')
        raise SystemExit(1)
    print('ALL 60Hz VALIDATION CHECKS PASSED!')


if __name__ == '__main__':
    main()
