"""60Hz Mesh-Deformed Motion Validator, 20-Pose Audit Sheet & 24-Frame Motion Arcs Strip for ThingsMisprintTypeImp."""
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
from rigkit import all_attachment_names, load_rig, simulate  # noqa: E402

SPJSON = ROOT / 'STS2_Things/animations/monsters/misprint_type_imp/misprint_type_imp.spjson'
OUT_AUDIT = HERE / 'out/pose_audit.jpg'
OUT_ARCS = HERE / 'out/motion_arcs_audit.jpg'

EXPECTED_CLIPS = {
    'idle_loop':      2.40,
    'idle_shield':    2.40,
    'attack':         1.10,
    'attack_shield':  1.10,
    'roller':         1.32,
    'roller_shield':  1.32,
    'press':          1.22,
    'press_shield':   1.22,
    'swap_to_shield': 0.78,
    'swap_to_blade':  0.78,
    'hurt':           0.52,
    'hurt_shield':    0.52,
    'die':            0.95,
    'die_shield':     0.95,
    'cast':           1.22,
    'power_up':       1.22,
    'summon':         0.78,
    'revive':         0.78,
}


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


def render_pose(rig, sk, parts_im, frame, W=380, H=350, ox=195, oy=306, scale=0.28):
    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 30.0
    canvas[..., 1] = 34.0
    canvas[..., 2] = 44.0
    canvas[..., 3] = 255.0
    # Floor line at Spine y = 0
    cv2.line(canvas, (0, oy), (W, oy), (108, 114, 132, 255), 1)
    cv2.line(canvas, (ox, oy - 8), (ox, oy + 8), (130, 140, 160, 255), 1)

    Wm = sk.world(frame['pose'])
    for sl in rig['slots']:
        sname = sl['name']
        att = resolve_slot_attachment(sl, frame)
        if not att:
            continue
        if sname in rigdef.GLOW_OF:
            a_val = frame['glow'].get(sname, 0.0) * rigdef.GLOW_ALPHA
            col = (1.0, 1.0, 1.0, a_val)
        else:
            default_a = 0.0 if sname in rigdef.HIDDEN_AT_REST else 1.0
            col = frame['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
        if col[3] <= 0.01:
            continue

        m = rig['mesh'][att]
        im = parts_im[att]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(rig, sk, att, Wm)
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
            if abs((r_dst[1, 0] - r_dst[0, 0]) * (r_dst[2, 1] - r_dst[0, 1]) -
                   (r_dst[1, 1] - r_dst[0, 1]) * (r_dst[2, 0] - r_dst[0, 0])) < 1e-4:
                continue
            M = cv2.getAffineTransform(r_src, r_dst)
            warped = cv2.warpAffine(
                patch, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT_101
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
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _max_bone_diff(w0: dict, w1: dict) -> float:
    return max(float(np.hypot(w0[b][0, 2] - w1[b][0, 2], w0[b][1, 2] - w1[b][1, 2])) for b in w0)


def main() -> None:
    rig, sk = load_rig()
    parts_im = {n: np.array(Image.open(HERE / f'parts/{n}.png').convert('RGBA')) for n in all_attachment_names()}

    # 1. Verify exact 18 clips (14 core + 4 compatibility aliases) & durations
    assert set(anims.ANIMS.keys()) == set(EXPECTED_CLIPS.keys()), (
        f'Clip mismatch: {set(anims.ANIMS.keys()) ^ set(EXPECTED_CLIPS.keys())}'
    )
    for cname, exp_dur in EXPECTED_CLIPS.items():
        dur, _ = anims.ANIMS[cname]
        assert abs(dur - exp_dur) < 1e-4, f'{cname} dur={dur}, expected {exp_dur}'

    sp_data = json.loads(SPJSON.read_text('utf-8'))
    assert set(sp_data['animations'].keys()) == set(EXPECTED_CLIPS.keys()), 'Packaged spjson clip mismatch!'

    neg_scales = 0
    inversions = 0
    inv_samples: list[str] = []
    max_foot_err = 0.0
    max_loop_drift = 0.0
    max_stance_err = 0.0
    die_floor_mins: dict[str, dict[str, float]] = {}

    rest_far_ank_y = float(sk.setup['leg_far_ankle'][1])
    rest_near_ank_y = float(sk.setup['leg_near_ankle'][1])

    all_sim = {}
    for cname, dur, loop in anims.CLIPS:
        frames = simulate(sk, anims, cname, dur, loop)
        all_sim[cname] = frames

        is_blade_clip = cname in ('idle_loop', 'attack', 'roller', 'press', 'hurt', 'die')
        is_shield_clip = cname in ('idle_shield', 'attack_shield', 'roller_shield', 'press_shield', 'hurt_shield', 'die_shield')
        min_stamp_sx = 10.0

        # Reference planted ankle positions for idle clips (exact floor y AND zero slide across loop)
        idle_w0 = sk.world(frames[0]['pose']) if cname in ('idle_loop', 'idle_shield') else None
        ref_far_ank = np.array([idle_w0['leg_far_ankle'][0, 2], rest_far_ank_y], dtype=np.float32) if idle_w0 else None
        ref_near_ank = np.array([idle_w0['leg_near_ankle'][0, 2], rest_near_ank_y], dtype=np.float32) if idle_w0 else None

        for fi, fr in enumerate(frames):
            tt = fr['t']
            for b, v in fr['pose'].items():
                if v[3] <= 0.0 or v[4] <= 0.0:
                    neg_scales += 1
                if b == 'stamp_flip':
                    min_stamp_sx = min(min_stamp_sx, v[3])

            att_stamp = fr['slot_att'].get('stamp')
            if is_blade_clip:
                assert att_stamp == 'stamp_blade', f'{cname}@{tt}: expected stamp_blade, got {att_stamp}'
            elif is_shield_clip:
                assert att_stamp == 'stamp_shield', f'{cname}@{tt}: expected stamp_shield, got {att_stamp}'
            elif cname == 'swap_to_shield':
                exp = 'stamp_shield' if tt >= 0.36 - 1e-5 else 'stamp_blade'
                assert att_stamp == exp, f'{cname}@{tt}: expected {exp}, got {att_stamp}'
            elif cname == 'swap_to_blade':
                exp = 'stamp_blade' if tt >= 0.36 - 1e-5 else 'stamp_shield'
                assert att_stamp == exp, f'{cname}@{tt}: expected {exp}, got {att_stamp}'

            Wm = sk.world(fr['pose'])

            if cname in ('idle_loop', 'idle_shield'):
                e_f = float(np.hypot(Wm['leg_far_ankle'][0, 2] - ref_far_ank[0], Wm['leg_far_ankle'][1, 2] - ref_far_ank[1]))
                e_n = float(np.hypot(Wm['leg_near_ankle'][0, 2] - ref_near_ank[0], Wm['leg_near_ankle'][1, 2] - ref_near_ank[1]))
                max_foot_err = max(max_foot_err, e_f, e_n)

            # Exhaustive triangle inversion check on EVERY 60Hz frame across ALL visible slots!
            for sl in rig['slots']:
                sname = sl['name']
                if sname in rigdef.HIDDEN_AT_REST or sname in rigdef.GLOW_OF:
                    continue
                att = resolve_slot_attachment(sl, fr)
                if not att:
                    continue
                pts = deform_mesh(rig, sk, att, Wm)
                tris = np.array(rig['mesh'][att]['tris'], dtype=np.int32).reshape(-1, 3)
                p0, p1, p2 = pts[tris[:, 0]], pts[tris[:, 1]], pts[tris[:, 2]]
                area = (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p1[:, 1] - p0[:, 1]) * (p2[:, 0] - p0[:, 0])
                inv_cnt = int(np.sum(area > 1e-2))
                if inv_cnt > 0:
                    inversions += inv_cnt
                    if len(inv_samples) < 12:
                        inv_samples.append(f'{cname}@{tt:.3f}:{att}({inv_cnt})')

        if cname in ('swap_to_shield', 'swap_to_blade'):
            assert 0.05 <= min_stamp_sx <= 0.12, f'{cname} stamp_flip min_sx={min_stamp_sx:.4f} out of [0.05..0.12]!'

        if loop:
            w0 = sk.world(frames[0]['pose'])
            w1 = sk.world(frames[-1]['pose'])
            drift = _max_bone_diff(w0, w1)
            max_loop_drift = max(max_loop_drift, drift)
            assert drift < 0.05, f'Loop drift on {cname}: {drift:.3f}px'

        if cname in ('die', 'die_shield'):
            Wm_end = sk.world(frames[-1]['pose'])
            mins = {}
            for att_check in ('head', 'torso', 'neck_collar', 'leg_far', 'leg_near', 'arm_roller', 'roller_drum', 'arm_stamp'):
                pts = deform_mesh(rig, sk, att_check, Wm_end)
                mins[att_check] = round(float(pts[:, 1].min()), 2)
            die_floor_mins[cname] = mins

    # Verify seamless start/end stance continuity across all action & swap clips
    w_blade = sk.world(all_sim['idle_loop'][0]['pose'])
    w_shield = sk.world(all_sim['idle_shield'][0]['pose'])
    stance_checks = [
        ('attack', True, True),
        ('roller', True, True),
        ('press', True, True),
        ('hurt', True, True),
        ('die', True, False),
        ('attack_shield', False, True),
        ('roller_shield', False, True),
        ('press_shield', False, True),
        ('hurt_shield', False, True),
        ('die_shield', False, False),
    ]
    for cname, start_blade, check_end in stance_checks:
        ref_w = w_blade if start_blade else w_shield
        e0 = _max_bone_diff(sk.world(all_sim[cname][0]['pose']), ref_w)
        max_stance_err = max(max_stance_err, e0)
        if check_end:
            e1 = _max_bone_diff(sk.world(all_sim[cname][-1]['pose']), ref_w)
            max_stance_err = max(max_stance_err, e1)

    e_s2s_0 = _max_bone_diff(sk.world(all_sim['swap_to_shield'][0]['pose']), w_blade)
    e_s2s_1 = _max_bone_diff(sk.world(all_sim['swap_to_shield'][-1]['pose']), w_shield)
    e_s2b_0 = _max_bone_diff(sk.world(all_sim['swap_to_blade'][0]['pose']), w_shield)
    e_s2b_1 = _max_bone_diff(sk.world(all_sim['swap_to_blade'][-1]['pose']), w_blade)
    max_stance_err = max(max_stance_err, e_s2s_0, e_s2s_1, e_s2b_0, e_s2b_1)

    pw, ph = rig['page']
    print(
        f'60Hz validation: clips={len(anims.CLIPS)}, bones={len(rig["bones"])}, atlas={pw}x{ph}, '
        f'neg_scales={neg_scales}, inversions={inversions}, '
        f'max_foot_err={max_foot_err:.4f}px, max_loop_drift={max_loop_drift:.4f}px, '
        f'max_stance_err={max_stance_err:.4f}px'
    )
    if inv_samples:
        print('Inversion samples:', ', '.join(inv_samples))
    print(f'Die final floor min_y (Spine Y-up, floor=0): {die_floor_mins}')

    # Always render BOTH audit sheets BEFORE asserting so we can visually diagnose any issue immediately!
    # 1. 20-pose contact sheet -> out/pose_audit.jpg
    samples = [
        ('idle_blade 0.00 STANCE',  'idle_loop',      0.00),
        ('idle_blade 0.65 GLANCE',  'idle_loop',      0.65),
        ('idle_shield 0.00 GUARD',  'idle_shield',    0.00),
        ('attack 0.34 COIL',        'attack',         0.34),
        ('attack 0.48 SLAM',        'attack',         0.48),

        ('roller 0.25 LOW-COIL',    'roller',         0.25),
        ('roller 0.42 UP-WHIP',     'roller',         0.42),
        ('roller 0.60 OVERHEAD',    'roller',         0.60),
        ('roller 0.78 SMASH',       'roller',         0.78),
        ('press 0.36 HOVER',        'press',          0.36),

        ('press 0.52 CRUSH',        'press',          0.52),
        ('swap->SH 0.15 CROUCH',    'swap_to_shield', 0.15),
        ('swap->SH 0.35 EDGE',      'swap_to_shield', 0.35),
        ('swap->SH 0.45 POP',       'swap_to_shield', 0.45),
        ('swap->BL 0.45 POP',       'swap_to_blade',  0.45),

        ('hurt 0.06 CHEST-HIT',     'hurt',           0.06),
        ('hurt 0.13 WHIPLASH',      'hurt',           0.13),
        ('die 0.68 CRASH-KICK',     'die',            0.68),
        ('die 0.95 REST',           'die',            0.95),
        ('die_shield 0.95 REST',    'die_shield',     0.95),
    ]
    cw, ch = 380, 350
    sheet = Image.new('RGB', (cw * 5, ch * 4), (22, 26, 34))
    for idx, (lbl, cname, tt) in enumerate(samples):
        frames = all_sim[cname]
        fi = min(len(frames) - 1, int(round(tt * 60)))
        tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], cw, ch))
        dr = ImageDraw.Draw(tile)
        dr.rectangle((6, 6, 224, 28), fill=(15, 18, 24))
        dr.text((12, 11), lbl, fill=(255, 232, 140))
        dr.rectangle((0, 0, cw - 1, ch - 1), outline=(58, 64, 78))
        sheet.paste(tile, ((idx % 5) * cw, (idx // 5) * ch))

    OUT_AUDIT.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(OUT_AUDIT, quality=93)
    print(f'Saved 20-pose audit sheet -> {OUT_AUDIT}')

    # 2. 24-frame dense consecutive-frame motion arcs strip -> out/motion_arcs_audit.jpg
    arc_rows = [
        ('attack',         [0.18, 0.34, 0.43, 0.48, 0.54, 0.72]),
        ('roller',         [0.24, 0.37, 0.42, 0.58, 0.78, 0.86]),
        ('swap_to_shield', [0.14, 0.28, 0.35, 0.42, 0.52, 0.62]),
        ('die',            [0.16, 0.36, 0.56, 0.68, 0.76, 0.95]),
    ]
    aw, ah = 340, 320
    arc_sheet = Image.new('RGB', (aw * 6, ah * 4), (22, 26, 34))
    for r_idx, (cname, ts) in enumerate(arc_rows):
        frames = all_sim[cname]
        for c_idx, tt in enumerate(ts):
            fi = min(len(frames) - 1, int(round(tt * 60)))
            tile = Image.fromarray(render_pose(rig, sk, parts_im, frames[fi], aw, ah, ox=176, oy=280, scale=0.255))
            dr = ImageDraw.Draw(tile)
            dr.rectangle((6, 6, 210, 28), fill=(15, 18, 24))
            dr.text((12, 11), f'{cname}  t={tt:.2f}s', fill=(165, 236, 255))
            dr.rectangle((0, 0, aw - 1, ah - 1), outline=(58, 64, 78))
            arc_sheet.paste(tile, (c_idx * aw, r_idx * ah))
    arc_sheet.save(OUT_ARCS, quality=93)
    print(f'Saved 24-frame motion arcs audit -> {OUT_ARCS}')

    assert neg_scales == 0, f'Found {neg_scales} non-positive scales!'
    assert inversions == 0, f'Found {inversions} inverted triangles! Samples: {inv_samples}'
    assert max_foot_err <= 1.0, f'Foot grounding error {max_foot_err:.3f}px > 1.0px!'
    assert max_stance_err <= 0.15, f'Stance continuity error {max_stance_err:.3f}px > 0.15px!'
    for dc in ('die', 'die_shield'):
        hmin = die_floor_mins[dc]['head']
        assert -4.0 <= hmin <= 20.0, f'{dc} final head min_y={hmin} out of grounded range [-4, 20]!'
        for part_k, val_y in die_floor_mins[dc].items():
            assert val_y >= -6.0, f'{dc} final {part_k} sinks below floor: min_y={val_y}!'
    print('ALL VALIDATION ASSERTIONS PASSED!')


if __name__ == '__main__':
    main()
