"""V8 60Hz Mesh-Deformed Motion Validator, Floor-Lever Hinge & 2-Bone Arm IK Auditor, Track 0/1 Isolation Auditor,
Arm/Steam/Die-Clearance Auditor & 16-Pose Contact Sheet (with live Track 1 speedometer & alarm lamp compositing!)
for ThingsBrakeFiend V2."""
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

SPJSON = ROOT / 'STS2_Things/animations/monsters/brake_fiend/brake_fiend.spjson'
SCRATCH_OUT = HERE / 'scratch' / 'brake_fiend_rig_sheet.png'
FLAIL_AUDIT_OUT = HERE / 'scratch' / 'v9_chain_flail_audit.png'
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


def compose_tracks(frame_t0: dict, frame_t1: dict | None) -> dict:
    if frame_t1 is None:
        return frame_t0
    out = {
        't': frame_t0['t'],
        'pose': dict(frame_t0['pose']),
        'glow': dict(frame_t0['glow']),
        'tint': frame_t0['tint'],
        'slot_rgba': dict(frame_t0['slot_rgba']),
        'slot_att': dict(frame_t0['slot_att']),
    }
    for b in rigdef.TRACK1_BONES:
        if b in frame_t1['pose']:
            out['pose'][b] = frame_t1['pose'][b]
    for s in rigdef.TRACK1_SLOTS:
        if s in frame_t1['glow']:
            out['glow'][s] = frame_t1['glow'][s]
        if s in frame_t1['slot_rgba']:
            out['slot_rgba'][s] = frame_t1['slot_rgba'][s]
    return out


def render_pose(rig, sk, parts_im, frame, W=460, H=380, ox=242, oy=334, scale=0.295):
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


def _stance_audit(sk, frames: list[dict], stance_intervals: dict[str, list[tuple[float, float]]]) -> tuple[float, float, float]:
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
    sp = json.loads(SPJSON.read_text('utf-8'))
    all_parts = list(rigdef.ORDER) + list(rigdef.GLOW_OF)
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_parts}

    neg_scales = 0
    inversions = 0
    inv_details: list[str] = []
    loop_max_err = 0.0
    loop_rot_err = 0.0
    die_min_y = 9999.0
    die_head_lever_gap = 0.0
    die_hand_l_min_y = 9999.0
    die_wheel_min_y = 9999.0
    max_planted_ankle_rot_all = 0.0
    lever_base_drift_px = 0.0
    lever_grip_ik_max_err_sim = 0.0
    lever_grip_ik_max_err_spjson = 0.0
    lever_grip_worst_info = ''
    arm_l_max_reach_frac = 0.0
    arm_l_worst_reach_info = ''
    arm_r_sh_min = 999.0
    arm_r_sh_max = -999.0
    max_steam_alpha = 0.0
    max_smear_alpha = 0.0
    pull_brake_lever_min = 999.0
    pull_brake_lever_max = -999.0
    wheel_max_launch_px = 0.0
    wheel_launch_best_info = ''
    wheel_launch_min_y = 9999.0
    wheel_launch_min_y_info = ''
    chain_launch_min_y = 9999.0
    tether_endpoint_max_err_sim = 0.0
    tether_endpoint_max_err_spjson = 0.0
    tether_worst_info = ''
    tether_max_drot_deg = 0.0

    skip_inv = {
        'ground_shadow', 'steam_l1', 'steam_l2', 'steam_r1', 'steam_r2',
        'brake_spark_core', 'brake_spark_spray', 'wheel_smear', 'wheel_spark',
    }
    W_rest = sk.world({})
    lb_rest_pos = W_rest['lever_base'][:2, 2].copy()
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
    t1_set = set(rigdef.TRACK1_CLIPS)
    gripped_set = set(anims.GRIPPED_CLIPS)
    L_arm_tot = anims._ARM_L_L1 + anims._ARM_L_L2

    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        sim_cache[cname] = frames
        is_t1 = cname in t1_set
        is_gripped = cname in gripped_set
        anim_sp = sp['animations'][cname]

        for fi, fr in enumerate(frames):
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
            if 'arm_r_sh' in fr['pose']:
                r_sh = fr['pose']['arm_r_sh'][0]
                arm_r_sh_min = min(arm_r_sh_min, r_sh)
                arm_r_sh_max = max(arm_r_sh_max, r_sh)

            for sb in ('steam_l1', 'steam_l2', 'steam_r1', 'steam_r2'):
                if sb in fr['slot_rgba']:
                    max_steam_alpha = max(max_steam_alpha, float(fr['slot_rgba'][sb][3]))
            if 'wheel_smear' in fr['slot_rgba']:
                max_smear_alpha = max(max_smear_alpha, float(fr['slot_rgba']['wheel_smear'][3]))

            Wm = sk.world(fr['pose'])
            lb_err = float(np.linalg.norm(Wm['lever_base'][:2, 2] - lb_rest_pos))
            lever_base_drift_px = max(lever_base_drift_px, lb_err)

            if cname == 'pull_brake':
                lr = fr['pose'].get('brake_lever', (0.0,))[0]
                pull_brake_lever_min = min(pull_brake_lever_min, lr)
                pull_brake_lever_max = max(pull_brake_lever_max, lr)

            if cname in ('attack', 'multi_attack'):
                p_wh = Wm['wheel_throw'][:2, 2]
                p_fg = Wm['hand_r_grip'][:2, 2]
                d_launch = float(np.linalg.norm(p_wh - p_fg))
                if d_launch > wheel_max_launch_px:
                    wheel_max_launch_px = d_launch
                    wheel_launch_best_info = f'{cname}@{fr["t"]:.3f}s (dist={d_launch:.1f}px, wh=({p_wh[0]:.0f},{p_wh[1]:.0f}))'
                wh_pts = deform_mesh(rig, sk, 'brake_wheel', Wm)
                wy_min = float(wh_pts[:, 1].min())
                if wy_min < wheel_launch_min_y:
                    wheel_launch_min_y = wy_min
                    wheel_launch_min_y_info = f'{cname}@{fr["t"]:.3f}s'
                ch_pts = deform_mesh(rig, sk, 'chain', Wm)
                chain_launch_min_y = min(chain_launch_min_y, float(ch_pts[:, 1].min()))

                vis_tethers = [
                    k for k in range(1, 8)
                    if float(fr['slot_rgba'].get(f'tether_{k}', (1, 1, 1, 0))[3]) > 0.02
                ]
                if vis_tethers:
                    L_seg = float(rigdef.TETHER_LEN)
                    # Check sim tether endpoints & consecutive joints
                    M1 = Wm['tether_1']
                    end1 = (M1 @ np.array([L_seg, 0.0, 1.0]))[:2]
                    e_wh = float(np.linalg.norm(end1 - p_wh))
                    last_k = vis_tethers[-1]
                    start_last = Wm[f'tether_{last_k}'][:2, 2]
                    e_fg = float(np.linalg.norm(start_last - p_fg))
                    e_jnt = 0.0
                    for idx_v in range(len(vis_tethers) - 1):
                        ka, kb = vis_tethers[idx_v], vis_tethers[idx_v + 1]
                        end_kb = (Wm[f'tether_{kb}'] @ np.array([L_seg, 0.0, 1.0]))[:2]
                        start_ka = Wm[f'tether_{ka}'][:2, 2]
                        e_jnt = max(e_jnt, float(np.linalg.norm(end_kb - start_ka)))
                    e_sim = max(e_wh, e_fg, e_jnt)
                    if e_sim > tether_endpoint_max_err_sim:
                        tether_endpoint_max_err_sim = e_sim

                    # Also verify exact shipped .spjson tether endpoints!
                    Wm_sp = sk.world(_eval_spjson_pose(anim_sp, fr['t']))
                    end1_sp = (Wm_sp['tether_1'] @ np.array([L_seg, 0.0, 1.0]))[:2]
                    e_wh_sp = float(np.linalg.norm(end1_sp - Wm_sp['wheel_throw'][:2, 2]))
                    e_fg_sp = float(np.linalg.norm(Wm_sp[f'tether_{last_k}'][:2, 2] - Wm_sp['hand_r_grip'][:2, 2]))
                    e_jnt_sp = 0.0
                    for idx_v in range(len(vis_tethers) - 1):
                        ka, kb = vis_tethers[idx_v], vis_tethers[idx_v + 1]
                        end_kb = (Wm_sp[f'tether_{kb}'] @ np.array([L_seg, 0.0, 1.0]))[:2]
                        start_ka = Wm_sp[f'tether_{ka}'][:2, 2]
                        e_jnt_sp = max(e_jnt_sp, float(np.linalg.norm(end_kb - start_ka)))
                    e_sp = max(e_wh_sp, e_fg_sp, e_jnt_sp)
                    if e_sp > tether_endpoint_max_err_spjson:
                        tether_endpoint_max_err_spjson = e_sp
                        tether_worst_info = f'{cname}@{fr["t"]:.3f}s (sim={e_sim:.3f}px, spjson={e_sp:.3f}px, wh={e_wh_sp:.2f}, fg={e_fg_sp:.2f}, jnt={e_jnt_sp:.2f})'

                    # Verify zero 360-deg rotation wrap snap between consecutive frames on visible tethers!
                    if fi > 0:
                        prev_fr = frames[fi - 1]
                        for k in vis_tethers:
                            tn = f'tether_{k}'
                            if float(prev_fr['slot_rgba'].get(tn, (1, 1, 1, 0))[3]) > 0.02:
                                dr = abs(fr['pose'].get(tn, (0.0,))[0] - prev_fr['pose'].get(tn, (0.0,))[0])
                                tether_max_drot_deg = max(tether_max_drot_deg, dr)

            if is_gripped:
                p_hand = Wm['hand_l_grip'][:2, 2]
                p_grip = Wm['lever_grip'][:2, 2]
                g_err = float(np.linalg.norm(p_hand - p_grip))
                if g_err > lever_grip_ik_max_err_sim:
                    lever_grip_ik_max_err_sim = g_err
                M_inv = np.linalg.inv(Wm['torso'])
                g_loc = (M_inv @ np.array([p_grip[0], p_grip[1], 1.0]))[:2]
                r_frac = float(np.hypot(g_loc[0] - anims._ARM_L_SH_IN_TORSO[0], g_loc[1] - anims._ARM_L_SH_IN_TORSO[1])) / L_arm_tot
                if r_frac > arm_l_max_reach_frac:
                    arm_l_max_reach_frac = r_frac
                    arm_l_worst_reach_info = f'{cname}@{fr["t"]:.3f}s (reach={r_frac:.4f})'

                Wm_sp = sk.world(_eval_spjson_pose(anim_sp, fr['t']))
                g_err_sp = float(np.linalg.norm(Wm_sp['hand_l_grip'][:2, 2] - Wm_sp['lever_grip'][:2, 2]))
                if g_err_sp > lever_grip_ik_max_err_spjson:
                    lever_grip_ik_max_err_spjson = g_err_sp
                    lever_grip_worst_info = f'{cname}@{fr["t"]:.3f}s (sim={g_err:.4f}px, spjson={g_err_sp:.4f}px)'

            if not is_t1 and 0 < fi < len(frames) - 1:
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

            if not is_t1:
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
                    'torso', 'dial_housing', 'head', 'pipe_l', 'pipe_r', 'brake_lever',
                    'arm_l_forearm', 'arm_r_forearm', 'brake_wheel',
                    'thigh_l', 'shin_l', 'boot_l', 'thigh_r', 'shin_r', 'boot_r',
                ):
                    pts = deform_mesh(rig, sk, sname, Wm)
                    die_min_y = min(die_min_y, float(pts[:, 1].min()))
                head_pts = deform_mesh(rig, sk, 'head', Wm)
                lever_grip_x = float(Wm['lever_grip'][0, 2])
                die_head_lever_gap = float(head_pts[:, 0].min()) - lever_grip_x
                die_hand_l_min_y = float(deform_mesh(rig, sk, 'arm_l_forearm', Wm)[:, 1].min())
                die_wheel_min_y = float(deform_mesh(rig, sk, 'brake_wheel', Wm)[:, 1].min())

        if loop:
            W0 = sk.world(frames[0]['pose'])
            W1 = sk.world(frames[-1]['pose'])
            for b in sk.idx:
                err = float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2]))
                r_err = float(np.linalg.norm(W0[b][:2, :2] - W1[b][:2, :2]))
                loop_max_err = max(loop_max_err, err)
                loop_rot_err = max(loop_rot_err, r_err)

    idle_rot, idle_x, idle_y = _stance_audit(sk, sim_cache['idle_loop'], {'ankle_l': [(0.0, 3.20)], 'ankle_r': [(0.0, 3.20)]})
    hs_rot, hs_x, hs_y = _stance_audit(sk, sim_cache['high_speed_idle_loop'], {'ankle_l': [(0.0, 1.60)], 'ankle_r': [(0.0, 1.60)]})
    rl_rot, rl_x, rl_y = _stance_audit(sk, sim_cache['redline_idle_loop'], {'ankle_l': [(0.0, 1.20)], 'ankle_r': [(0.0, 1.20)]})
    sum_rot, sum_x, sum_y = _stance_audit(sk, sim_cache['summon'], {'ankle_l': [(0.0, 0.90)], 'ankle_r': [(0.0, 0.90)]})

    isolation_errors: list[str] = []
    for cname, anim_data in sp['animations'].items():
        b_keys = set(anim_data.get('bones', {}).keys())
        s_keys = set(anim_data.get('slots', {}).keys())
        if cname in t1_set:
            extra_b = b_keys - set(rigdef.TRACK1_BONES)
            extra_s = s_keys - set(rigdef.TRACK1_SLOTS)
            if extra_b or extra_s:
                isolation_errors.append(f'{cname} leaked bones={extra_b} slots={extra_s}')
            if 'gauge_needle' not in b_keys:
                isolation_errors.append(f'{cname} missing gauge_needle timeline')
            if 'alarm_glow' not in s_keys:
                isolation_errors.append(f'{cname} missing alarm_glow timeline')
        else:
            bad_b = b_keys & set(rigdef.TRACK1_BONES)
            bad_s = s_keys & set(rigdef.TRACK1_SLOTS)
            if bad_b or bad_s:
                isolation_errors.append(f'Track0 {cname} touched Track1 channels bones={bad_b} slots={bad_s}')

    gauge_means = []
    gauge_report = []
    for g in range(6):
        frs = sim_cache[f'gauge_{g}']
        angs = [fr['pose']['gauge_needle'][0] for fr in frs]
        alarms = [fr['glow']['alarm_glow'] for fr in frs]
        mean_a = float(np.mean(angs))
        gauge_means.append(mean_a)
        gauge_report.append(
            f'gauge_{g}: needle={mean_a:+7.2f} deg (range [{min(angs):+6.2f}..{max(angs):+6.2f}]), '
            f'alarm_alpha=[{min(alarms):.2f}..{max(alarms):.2f}]'
        )
    monotonic_cw = all(gauge_means[i] > gauge_means[i + 1] for i in range(5))

    lever_grip_ik_max_err_px = max(lever_grip_ik_max_err_sim, lever_grip_ik_max_err_spjson)
    tether_endpoint_max_err_px = max(tether_endpoint_max_err_sim, tether_endpoint_max_err_spjson)
    pull_arc_span = pull_brake_lever_max - pull_brake_lever_min

    print('60Hz Validation Summary (ThingsBrakeFiend V9 — Articulated Chain-Flail):')
    print(f'  negative_scales            = {neg_scales}')
    print(f'  mesh_inversions            = {inversions}')
    if inv_details:
        print(f'  inversion_samples          = {inv_details}')
    print(f'  loop_max_err_px            = {loop_max_err:.4f} (rot_mat_err={loop_rot_err:.6f})')
    print(f'  die_final_min_y            = {die_min_y:.2f} (hand_l_y={die_hand_l_min_y:.1f}, wheel_y={die_wheel_min_y:.1f}, head_clear_lever_x={die_head_lever_gap:+.1f}px)')
    print(f'  max_planted_ankle_rot_all  = {max_planted_ankle_rot_all:.4f} deg')
    print(f'  lever_base_drift_px        = {lever_base_drift_px:.4f}')
    print(f'  lever_grip_ik_max_err_px   = {lever_grip_ik_max_err_px:.4f} (sim={lever_grip_ik_max_err_sim:.4f}, spjson={lever_grip_ik_max_err_spjson:.4f}; {lever_grip_worst_info})')
    print(f'  arm_l_max_reach_frac       = {arm_l_max_reach_frac:.4f} ({arm_l_worst_reach_info})')
    print(f'  arm_r_sh_range_deg         = [{arm_r_sh_min:+.2f} .. {arm_r_sh_max:+.2f}] (bound [-72..+55])')
    print(f'  wheel_max_launch_px        = {wheel_max_launch_px:.2f} (>=480.0; {wheel_launch_best_info})')
    print(f'  tether_endpoint_max_err_px = {tether_endpoint_max_err_px:.4f} (<3.0; sim={tether_endpoint_max_err_sim:.4f}, spjson={tether_endpoint_max_err_spjson:.4f}; {tether_worst_info})')
    print(f'  tether_max_frame_drot_deg  = {tether_max_drot_deg:.2f} deg (no 360-wrap snap!)')
    print(f'  wheel_launch_min_y         = {wheel_launch_min_y:.2f} px (>= -20.0; {wheel_launch_min_y_info}; chain_min_y={chain_launch_min_y:.1f}px)')
    print(f'  vfx_alpha_caps             = max_steam={max_steam_alpha:.3f} (<=0.56), max_smear={max_smear_alpha:.3f} (<=0.65)')
    print(f'  pull_brake_lever_arc_deg   = [{pull_brake_lever_max:+.2f} .. {pull_brake_lever_min:+.2f}] (span={pull_arc_span:.2f} deg)')
    print(f'  idle_loop   stance audit   = rot:{idle_rot:.4f} deg, x_drift:{idle_x:.4f} px, y_lift:{idle_y:.4f} px')
    print(f'  high_speed  stance audit   = rot:{hs_rot:.4f} deg, x_drift:{hs_x:.4f} px, y_lift:{hs_y:.4f} px')
    print(f'  redline     stance audit   = rot:{rl_rot:.4f} deg, x_drift:{rl_x:.4f} px, y_lift:{rl_y:.4f} px')
    print(f'  summon      stance audit   = rot:{sum_rot:.4f} deg, x_drift:{sum_x:.4f} px, y_lift:{sum_y:.4f} px')
    print(f'  track0_track1_isolation    = {"PASS (0 leaks)" if not isolation_errors else isolation_errors}')
    print(f'  gauge_monotonic_cw_sweep   = {monotonic_cw}')
    for line in gauge_report:
        print(f'    {line}')
    print(f'  packaged_bones             = {len(sp["bones"])}')
    print(f'  packaged_slots             = {len(sp["slots"])}')
    print(f'  packaged_clips ({len(sp["animations"])})        = {list(sp["animations"].keys())}')
    print(f'  packaged_events            = { {k: v.get("events") for k, v in sp["animations"].items() if "events" in v} }')

    # Wide-framed V9 16-Pose Contact Sheet (launched chain-flail poses framed at scale=0.22, ox=330!)
    picks = [
        ('idle_loop',            0.00, 'gauge_0', 0.15, '1. Idle Rest + Seamless Wheel + G0', False),
        ('high_speed_idle_loop', 0.40, 'gauge_3', 0.15, '2. HighSpeed (360° Spin + Soft Wisps)', False),
        ('redline_idle_loop',    0.22, 'gauge_5', 0.15, '3. Redline (720° + Wisps) + G5', False),
        ('alert',                0.38, 'gauge_5', 0.15, '4. Alert High-Guard Flywheel Roar', False),
        ('attack',               0.29, 'gauge_2', 0.15, '5. Attack Overhead Hoist (0.29s)', True),
        ('attack',               0.50, 'gauge_2', 0.15, '6. Attack 640px Chain-Flail Hurl!', True),
        ('attack',               0.80, 'gauge_2', 0.15, '7. Attack Winch Reel Catenary', True),
        ('multi_attack',         0.34, 'gauge_4', 0.30, '8. Multi #1 Low Flail Cast (0.34s)', True),
        ('multi_attack',         0.52, 'gauge_4', 0.30, '9. Multi Overhead Lasso Orbit (0.52s)', True),
        ('multi_attack',         0.68, 'gauge_4', 0.30, '10. Multi #2 High Chain-Lash (0.68s)', True),
        ('multi_attack',         0.89, 'gauge_4', 0.30, '11. Multi High Overhead Apex (0.89s)', True),
        ('multi_attack',         1.04, 'gauge_4', 0.30, '12. Multi #3 FLOOR-SPARK SLAM (1.04s)!', True),
        ('multi_attack',         1.22, 'gauge_4', 0.30, '13. Multi Winch Reel-In (1.22s)', True),
        ('pull_brake',           0.54, 'gauge_5', 0.15, '14. PullBrake YANK (-43°!) + 2L Sparks', False),
        ('repressurize',         0.38, 'gauge_2', 0.15, '15. Repressurize 2-Click Valve Crank', False),
        ('die',                  1.28, 'gauge_0', 0.15, '16. Die Grounded Clear of Lever!', False),
    ]

    cw, ch = 500, 390
    sheet = Image.new('RGB', (cw * 4, ch * 4), (20, 22, 30))
    for idx, (c0, t0, c1, t1, label, is_wide) in enumerate(picks):
        f0 = min(sim_cache[c0], key=lambda f: abs(f['t'] - t0))
        f1 = min(sim_cache[c1], key=lambda f: abs(f['t'] - t1))
        comp = compose_tracks(f0, f1)
        if is_wide:
            img_arr = render_pose(rig, sk, parts_im, comp, W=cw, H=ch, ox=336, oy=342, scale=0.22)
        else:
            img_arr = render_pose(rig, sk, parts_im, comp, W=cw, H=ch, ox=265, oy=342, scale=0.295)
        tile = Image.fromarray(img_arr)
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, cw, 26], fill=(16, 18, 26))
        d.text((10, 6), label, fill=(248, 226, 152))
        col = idx % 4
        row = idx // 4
        sheet.paste(tile, (col * cw, row * ch))

    sheet.save(SCRATCH_OUT)
    print(f'Saved V9 16-pose contact sheet -> {SCRATCH_OUT}')

    # Dedicated 20-Frame Chain-Flail Sequence Strip (12x multi_attack + 8x attack -> scratch/v9_chain_flail_audit.png!)
    seq_picks = [
        ('multi_attack', 0.00, 'gauge_4', 0.30, 'M01: 0.00s Start'),
        ('multi_attack', 0.16, 'gauge_4', 0.30, 'M02: 0.16s Coil'),
        ('multi_attack', 0.27, 'gauge_4', 0.30, 'M03: 0.27s Cast Out'),
        ('multi_attack', 0.34, 'gauge_4', 0.30, 'M04: 0.34s HIT #1 Low Flail'),
        ('multi_attack', 0.45, 'gauge_4', 0.30, 'M05: 0.45s Lasso Rise'),
        ('multi_attack', 0.52, 'gauge_4', 0.30, 'M06: 0.52s Lasso Overhead Apex'),
        ('multi_attack', 0.68, 'gauge_4', 0.30, 'M07: 0.68s HIT #2 High Lash'),
        ('multi_attack', 0.89, 'gauge_4', 0.30, 'M08: 0.89s High Hammer Apex'),
        ('multi_attack', 0.99, 'gauge_4', 0.30, 'M09: 0.99s Slam Descent'),
        ('multi_attack', 1.04, 'gauge_4', 0.30, 'M10: 1.04s HIT #3 FLOOR SLAM!'),
        ('multi_attack', 1.22, 'gauge_4', 0.30, 'M11: 1.22s Winch Reel Catenary'),
        ('multi_attack', 1.34, 'gauge_4', 0.30, 'M12: 1.34s Clunk Catch Recoil'),
        ('attack',       0.00, 'gauge_2', 0.15, 'A01: 0.00s Idle Start'),
        ('attack',       0.29, 'gauge_2', 0.15, 'A02: 0.29s Overhead Hoist'),
        ('attack',       0.40, 'gauge_2', 0.15, 'A03: 0.40s Sweeping Hurl Arc'),
        ('attack',       0.50, 'gauge_2', 0.15, 'A04: 0.50s HIT 640px Flail!'),
        ('attack',       0.64, 'gauge_2', 0.15, 'A05: 0.64s Follow-Through'),
        ('attack',       0.78, 'gauge_2', 0.15, 'A06: 0.78s Winch Catenary Reel'),
        ('attack',       0.94, 'gauge_2', 0.15, 'A07: 0.94s Clank Gauntlet Catch'),
        ('attack',       1.16, 'gauge_2', 0.15, 'A08: 1.16s Settle -> Idle'),
    ]
    sw, sh = 500, 380
    strip = Image.new('RGB', (sw * 4, sh * 5), (20, 22, 30))
    for idx, (c0, t0, c1, t1, label) in enumerate(seq_picks):
        f0 = min(sim_cache[c0], key=lambda f: abs(f['t'] - t0))
        f1 = min(sim_cache[c1], key=lambda f: abs(f['t'] - t1))
        comp = compose_tracks(f0, f1)
        tile = Image.fromarray(render_pose(rig, sk, parts_im, comp, W=sw, H=sh, ox=336, oy=334, scale=0.22))
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, sw, 26], fill=(16, 18, 26))
        col_txt = (255, 228, 144) if c0 == 'multi_attack' else (164, 232, 255)
        d.text((10, 6), label, fill=col_txt)
        strip.paste(tile, ((idx % 4) * sw, (idx // 4) * sh))
    strip.save(FLAIL_AUDIT_OUT)
    print(f'Saved V9 20-frame chain-flail sequence audit -> {FLAIL_AUDIT_OUT}')

    failed = (
        neg_scales > 0
        or inversions > 0
        or loop_max_err >= 0.01
        or loop_rot_err >= 0.001
        or bool(isolation_errors)
        or (not monotonic_cw)
        or lever_base_drift_px > 0.0001
        or lever_grip_ik_max_err_px >= 1.0
        or arm_l_max_reach_frac >= 0.97
        or arm_r_sh_min < -72.0
        or arm_r_sh_max > 55.0
        or wheel_max_launch_px < 480.0
        or tether_endpoint_max_err_px >= 3.0
        or wheel_launch_min_y < -20.0
        or max_steam_alpha > 0.561
        or max_smear_alpha > 0.651
        or pull_arc_span < 52.0
        or max_planted_ankle_rot_all > 0.05
        or idle_rot > 0.05 or idle_x > 0.05 or idle_y > 0.05
        or hs_rot > 0.05 or hs_x > 0.05 or hs_y > 0.05
        or rl_rot > 0.05 or rl_x > 0.05 or rl_y > 0.05
        or sum_rot > 0.05 or sum_x > 0.05 or sum_y > 0.05
        or die_min_y < -22.0
        or die_head_lever_gap < 20.0
    )
    if failed:
        raise SystemExit(1)


if __name__ == '__main__':
    main()
